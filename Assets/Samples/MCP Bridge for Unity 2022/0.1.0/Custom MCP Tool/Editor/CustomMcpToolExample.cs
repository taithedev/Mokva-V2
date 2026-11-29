using Mcp2022.Editor;
using Newtonsoft.Json.Linq;
using UnityEditor;

public static class CustomMcpToolExample
{
    [UnityMcpTool(
        "project_selection_summary",
        "Return the names and instance IDs of the objects selected in this Unity project.",
        @"{""type"":""object"",""additionalProperties"":false}", ReadOnly = true)]
    public static JToken GetSelection(JObject arguments)
    {
        var items = new JArray();
        foreach (var selected in Selection.objects)
        {
            items.Add(new JObject
            {
                ["name"] = selected.name,
                ["instanceId"] = selected.GetInstanceID(),
                ["type"] = selected.GetType().FullName
            });
        }

        return new JObject { ["selection"] = items };
    }
}
