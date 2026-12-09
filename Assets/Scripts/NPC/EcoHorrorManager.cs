using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Events;
using StrandedAngler.Data;

namespace StrandedAngler.NPC
{
    /// <summary>
    /// Tracks ecosystemCorruption (0-100), drives eerie fog/horror atmosphere intensity,
    /// and selects dynamic JSON Dialogue Tree nodes for The Mysterious Wanderer.
    /// Releasing fish heals corruption; selling rare/mutant fish feeds his experiments.
    /// </summary>
    public class EcoHorrorManager : MonoBehaviour
    {
        [Header("JSON Dialogue Source")]
        [SerializeField] private TextAsset dialogueTreeJson;

        [Header("Events")]
        public UnityEvent<int> onCorruptionChanged;
        public UnityEvent<float> onFogIntensityUpdated;
        public UnityEvent<DialogueNodeData> onDialogueNodeSelected;

        private readonly Dictionary<string, DialogueNodeData> _nodesById = new Dictionary<string, DialogueNodeData>();
        private readonly List<DialogueNodeData> _allNodes = new List<DialogueNodeData>();

        private int _ecosystemCorruption;

        public int EcosystemCorruption => _ecosystemCorruption;
        public float NormalizedHorrorFactor => Mathf.Clamp01(_ecosystemCorruption / 100f);

        private void Awake()
        {
            LoadDialogueTree();
        }

        public void LoadDialogueTree()
        {
            _nodesById.Clear();
            _allNodes.Clear();

            string json = dialogueTreeJson != null ? dialogueTreeJson.text : TryReadFallbackJson();
            if (string.IsNullOrEmpty(json))
            {
                Debug.LogWarning("[EcoHorrorManager] No wanderer_dialogues.json found.");
                return;
            }

            DialogueTreeRoot root = JsonUtility.FromJson<DialogueTreeRoot>(json);
            if (root?.nodes == null) return;

            foreach (DialogueNodeData node in root.nodes)
            {
                if (string.IsNullOrEmpty(node.id)) continue;
                _allNodes.Add(node);
                _nodesById[node.id] = node;
            }
        }

        public void SetCorruption(int value)
        {
            _ecosystemCorruption = Mathf.Clamp(value, 0, 100);
            onCorruptionChanged?.Invoke(_ecosystemCorruption);
            onFogIntensityUpdated?.Invoke(NormalizedHorrorFactor);
        }

        public void RecordFishSoldToWanderer(FishSpeciesData species)
        {
            int delta = species != null ? Mathf.Max(1, species.corruptionWeight) : 3;
            SetCorruption(_ecosystemCorruption + delta);
        }

        public void RecordFishCatchAndRelease(FishSpeciesData species)
        {
            int heal = species != null ? Mathf.Max(2, species.corruptionWeight / 2 + 2) : 4;
            SetCorruption(_ecosystemCorruption - heal);
        }

        public DialogueNodeData GetGreetingNode(int currentDay)
        {
            foreach (DialogueNodeData node in _allNodes)
            {
                if (!node.id.StartsWith("greet_")) continue;
                if (currentDay >= node.minDay && currentDay <= node.maxDay &&
                    _ecosystemCorruption >= node.minCorruption && _ecosystemCorruption <= node.maxCorruption)
                {
                    onDialogueNodeSelected?.Invoke(node);
                    return node;
                }
            }

            DialogueNodeData fallback = _allNodes.Count > 0 ? _allNodes[0] : null;
            if (fallback != null) onDialogueNodeSelected?.Invoke(fallback);
            return fallback;
        }

        public DialogueNodeData GetLoreNode()
        {
            string targetId = _ecosystemCorruption >= 66
                ? "lore_horror"
                : (_ecosystemCorruption >= 26 ? "lore_mid" : "lore_early");
            return GetNodeById(targetId) ?? GetNodeById("lore_early");
        }

        public DialogueNodeData GetNodeById(string nodeId)
        {
            if (!string.IsNullOrEmpty(nodeId) && _nodesById.TryGetValue(nodeId, out DialogueNodeData node))
            {
                onDialogueNodeSelected?.Invoke(node);
                return node;
            }
            return null;
        }

        private static string TryReadFallbackJson()
        {
            string path = Path.Combine(Application.dataPath, "Data", "wanderer_dialogues.json");
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
    }
}
