namespace Bon.Serializer.Schemas;

/// <summary>
/// Fills the stores with schemas and layouts.
/// This class is only used during the creation of a BonSerializer instance.
/// </summary>
internal sealed class SchemaLoader(
     LayoutFileConnection layoutFileConnection,
     LayoutStore layoutStore,
     SchemaStore schemaStore,
     ISourceGenerationContext sourceGenerationContext,
     bool writeGuidAsByteArray)
{
    /// <summary>
    /// The custom schemas from the source generation context.
    /// These schemas contain "fake" layout IDs until <see cref="UpdateSchemas"/> has run.
    /// </summary>
    private readonly List<Schema> _generatedSchemas = [];

    /// <summary>
    /// The layouts that need to be saved to the storage.
    /// These are the new layouts created for the schemas of the source generation context.
    /// </summary>
    private readonly List<Layout> _layoutsToSave = [];

    /// <summary>
    /// The schemas that need to receive a "real" layout ID.
    /// This list eventually contains all the custom schemas from the source generation context.
    /// The reason we postpone updating the schemas is that the layout IDs are used by <see cref="LayoutGrouper"/>
    /// to follow the members of the schemas, and there should not be a mix of "fake" and "real" layout IDs.
    /// </summary>
    private readonly List<(Schema Schema, int LayoutId)> _schemasToUpdate = [];

    private readonly MemberAccessChecker _memberAccessChecker = new(sourceGenerationContext.GetType().Assembly);

    /// <summary>
    /// Fills the stores with schemas and layouts.
    /// First adds the native schemas.
    /// Then loads the layouts from the storage.
    /// Then adds the schemas from the source generation context.
    /// Then links each custom schema to a layout. If there is no corresponding layout, a new layout is created.
    /// Then saves these new layouts to the storage.
    /// </summary>
    /// <returns>
    /// Whether new layouts were found and saved to the storage.
    /// </returns>
    public async Task<bool> RunAsync()
    {
        const int MAX_ATTEMPTS = 3;

        for (int i = 0; i < MAX_ATTEMPTS; i++)
        {
            if (await RunNowAsync().ConfigureAwait(false))
            {
                return _layoutsToSave.Count > 0;
            }

            ClearAll();
        }

        throw new IOException("Failed to save the new layouts to the storage.");
    }

    private async Task<bool> RunNowAsync()
    {
        schemaStore.AddNativeSchemas(writeGuidAsByteArray ? Schema.ByteArray : Schema.Guid);
        await layoutFileConnection.LoadLayoutsAsync().ConfigureAwait(false);
        sourceGenerationContext.LoadSchemas(OnSchemaLoaded);
        FindLayouts();
        UpdateSchemas();

        if (_layoutsToSave.Count == 0)
        {
            return true;
        }

        return await layoutFileConnection.TrySaveAsync(_layoutsToSave).ConfigureAwait(false);
    }

    /// <summary>
    /// Links every custom schema from the source generation context to a layout.
    /// The schemas and the layouts from the storage are divided into groups (see <see cref="LayoutGrouper"/>).
    /// A schema receives the layout of its group that is already in the storage. If there is more than one, the
    /// one with the lowest ID. If there is none, a new layout is created for the group and queued for saving.
    /// </summary>
    private void FindLayouts()
    {
        var grouper = new LayoutGrouper();

        foreach (var layout in layoutStore.Layouts)
        {
            grouper.Add(layout.Id, layout.Members);
        }

        foreach (var schema in _generatedSchemas)
        {
            grouper.Add(schema.LayoutId, schema.Members);
        }

        var groups = grouper.Run();
        var layoutIdOfGroup = new Dictionary<int, int>();

        foreach (var layout in layoutStore.Layouts)
        {
            layoutIdOfGroup.TryAdd(groups[layout.Id], layout.Id);
        }

        foreach (var schema in _generatedSchemas)
        {
            var layoutGroup = groups[schema.LayoutId];

            if (!layoutIdOfGroup.TryGetValue(layoutGroup, out var layoutId))
            {
                var layout = layoutStore.CreateLayout(schema.Members);
                layoutId = layout.Id;
                layoutIdOfGroup.Add(layoutGroup, layoutId);
                _layoutsToSave.Add(layout);
            }

            _schemasToUpdate.Add((schema, layoutId));
        }
    }

    private void UpdateSchemas()
    {
        foreach (var (schema, layoutId) in _schemasToUpdate)
        {
            schema.LayoutId = layoutId;
        }
    }

    /// <summary>
    /// Called by the source generation context for every record, union and enum.
    /// </summary>
    /// <param name="schema">The schema corresponding to the type. The schama contains "fake" layout IDs.</param>
    public void OnSchemaLoaded(Type type, Schema schema)
    {
        schemaStore.AddSchema(type, schema);

        if (!schema.IsCustom)
        {
            return;
        }

        // See bookmark 458282233.
        if (schema.LayoutId >= 0)
        {
            throw new InvalidOperationException("Expecting a negative Layout ID.");
        }

        if (schema.IsRecord)
        {
            _memberAccessChecker.ForbidHiddenMembers(type);
        }

        if (writeGuidAsByteArray)
        {
            schema.Members = schema.Members.Select(member => new SchemaMember(member.Id, ReplaceGuid(member.Schema))).ToArray();
        }

        _generatedSchemas.Add(schema);
    }

    /// <summary>
    /// Replaces the Guid schema by the schema of a byte array, also inside arrays and tuples.
    /// The generated readers and writers can still be used, because the body is the same.
    /// Custom schemas are returned as is, because <see cref="OnSchemaLoaded"/> is called for each of them.
    /// </summary>
    private static Schema ReplaceGuid(Schema schema)
    {
        if (schema.SchemaType == SchemaType.Guid)
        {
            return Schema.ByteArray;
        }

        return schema.SchemaArguments.Count == 0 ?
            schema : Schema.Create(schema.SchemaType, schema.SchemaArguments.Select(ReplaceGuid).ToArray());
    }

    private void ClearAll()
    {
        layoutStore.Clear();
        schemaStore.Clear();
        layoutFileConnection.Clear();
        _generatedSchemas.Clear();
        _layoutsToSave.Clear();
        _schemasToUpdate.Clear();
    }
}
