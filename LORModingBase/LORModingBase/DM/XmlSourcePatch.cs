using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace LORModingBase.DM
{
    // 记录显示基线，只把实际编辑的字段合并回原始 DOM，保留未知内容与文件归属。
    internal sealed class XmlSourcePatch
    {
        private sealed class Snapshot
        {
            public string Text;
            public Dictionary<string, string> Attributes;
            public List<XmlDataNode> Children;
        }

        private readonly Dictionary<string, XmlDocument> documents = new Dictionary<string, XmlDocument>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, byte[]> originalBytes = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<XmlDataNode, XmlElement> elements = new Dictionary<XmlDataNode, XmlElement>();
        private readonly Dictionary<XmlDataNode, Snapshot> baseline = new Dictionary<XmlDataNode, Snapshot>();

        public void AddDocument(string path, XmlDocument document)
        {
            documents.Add(path, document);
            originalBytes.Add(path, File.ReadAllBytes(path));
        }

        public void AddElement(XmlDataNode node, XmlElement element) { elements[node] = element; }

        public void CaptureBaseline(XmlDataNode root, bool replace = false)
        {
            if (!replace && baseline.Count != 0) return;
            baseline.Clear();
            Capture(root);
        }

        private void Capture(XmlDataNode node)
        {
            baseline[node] = new Snapshot { Text = node.innerText, Attributes = new Dictionary<string, string>(node.attribute),
                Children = node.subNodes.ToList() };
            foreach (var child in node.subNodes) Capture(child);
        }

        private bool Changed(XmlDataNode node)
        {
            Snapshot old;
            return !baseline.TryGetValue(node, out old) || old.Text != node.innerText
                || old.Attributes.Count != node.attribute.Count || old.Attributes.Any(pair => !node.attribute.ContainsKey(pair.Key) || node.attribute[pair.Key] != pair.Value)
                || !old.Children.SequenceEqual(node.subNodes) || node.subNodes.Any(Changed);
        }

        private static void MapClones(XmlNode original, XmlNode copy, Dictionary<XmlNode, XmlNode> map)
        {
            map[original] = copy;
            for (int i = 0; i < original.ChildNodes.Count; i++) MapClones(original.ChildNodes[i], copy.ChildNodes[i], map);
        }

        private void CreateElement(XmlDataNode node, XmlElement parent, Dictionary<XmlDataNode, XmlElement> newElements)
        {
            string[] name = node.name.Split(':');
            string prefix = name.Length == 1 ? (node.attribute.ContainsKey("xmlns") ? "" : parent.Prefix) : name[0];
            string ns = name.Length == 1 ? (node.attribute.ContainsKey("xmlns") ? node.attribute["xmlns"] : parent.NamespaceURI) : (node.attribute.ContainsKey("xmlns:" + prefix)
                ? node.attribute["xmlns:" + prefix] : parent.GetNamespaceOfPrefix(prefix));
            var element = parent.OwnerDocument.CreateElement(prefix, name.Last(), ns);
            parent.AppendChild(element);
            foreach (var pair in node.attribute.Where(pair => pair.Key == "xmlns" || pair.Key.StartsWith("xmlns:", StringComparison.Ordinal)))
            {
                var attribute = element.OwnerDocument.CreateAttribute(pair.Key == "xmlns" ? "" : "xmlns",
                    pair.Key == "xmlns" ? "xmlns" : pair.Key.Substring(6), "http://www.w3.org/2000/xmlns/");
                attribute.Value = pair.Value; element.Attributes.Append(attribute);
            }
            foreach (var pair in node.attribute.Where(pair => pair.Key != "xmlns" && !pair.Key.StartsWith("xmlns:", StringComparison.Ordinal)))
            {
                string[] parts = pair.Key.Split(':');
                var attribute = element.OwnerDocument.CreateAttribute(parts.Length == 1 ? "" : parts[0], parts.Last(),
                    parts.Length == 1 ? "" : element.GetNamespaceOfPrefix(parts[0]));
                attribute.Value = pair.Value; element.Attributes.Append(attribute);
            }
            bool mixed = node.textSegments != null && node.textSegments.Count == node.subNodes.Count + 1
                && string.Concat(node.textSegments) == node.innerText;
            string firstText = mixed ? node.textSegments[0] : node.innerText;
            if (!string.IsNullOrEmpty(firstText)) element.AppendChild(parent.OwnerDocument.CreateTextNode(firstText));
            for (int i = 0; i < node.subNodes.Count; i++)
            {
                CreateElement(node.subNodes[i], element, newElements);
                if (mixed && !string.IsNullOrEmpty(node.textSegments[i + 1]))
                    element.AppendChild(parent.OwnerDocument.CreateTextNode(node.textSegments[i + 1]));
            }
            newElements[node] = element;
        }

        private void Merge(XmlDataNode node, XmlElement element, Dictionary<XmlNode, XmlNode> map,
            Dictionary<XmlDataNode, XmlElement> newElements)
        {
            Snapshot old;
            if (!baseline.TryGetValue(node, out old)) return;
            foreach (string name in old.Attributes.Keys.Except(node.attribute.Keys)) element.RemoveAttribute(name);
            foreach (var pair in node.attribute)
                if (!old.Attributes.ContainsKey(pair.Key) || old.Attributes[pair.Key] != pair.Value) element.SetAttribute(pair.Key, pair.Value);
            if (old.Text != node.innerText)
            {
                var texts = element.ChildNodes.Cast<XmlNode>().Where(child => child.NodeType == XmlNodeType.Text || child.NodeType == XmlNodeType.CDATA).ToList();
                if (texts.Count == 0) element.PrependChild(element.OwnerDocument.CreateTextNode(node.innerText ?? ""));
                else
                {
                    element.ReplaceChild(element.OwnerDocument.CreateTextNode(node.innerText ?? ""), texts[0]);
                    foreach (var text in texts.Skip(1)) element.RemoveChild(text);
                }
            }
            MergeChildren(node, element, map, newElements);
        }

        private void MergeChildren(XmlDataNode node, XmlElement parent, Dictionary<XmlNode, XmlNode> map,
            Dictionary<XmlDataNode, XmlElement> newElements)
        {
            Snapshot old;
            if (!baseline.TryGetValue(node, out old)) return;
            foreach (var removed in old.Children.Except(node.subNodes))
            {
                XmlElement source;
                if (elements.TryGetValue(removed, out source) && map.ContainsKey(source))
                    map[source].ParentNode?.RemoveChild(map[source]);
            }
            foreach (var child in node.subNodes)
            {
                if (!Changed(child)) continue;
                XmlElement source;
                if (elements.TryGetValue(child, out source) && map.ContainsKey(source))
                    Merge(child, (XmlElement)map[source], map, newElements);
                else
                    CreateElement(child, parent, newElements);
            }
        }

        public bool Save(XmlDataNode root)
        {
            if (baseline.Count == 0) CaptureBaseline(root);
            if (!Changed(root)) return false;
            var copies = documents.ToDictionary(pair => pair.Key, pair => (XmlDocument)pair.Value.CloneNode(true), StringComparer.OrdinalIgnoreCase);
            var map = new Dictionary<XmlNode, XmlNode>();
            foreach (var pair in documents) MapClones(pair.Value, copies[pair.Key], map);
            var newElements = new Dictionary<XmlDataNode, XmlElement>();
            // 聚合根不对应某一个文件；每个已有条目仍写回自己的 DOM，新条目沿用源文件或主文件。
            foreach (var child in baseline[root].Children.Except(root.subNodes))
                if (elements.ContainsKey(child)) map[elements[child]].ParentNode?.RemoveChild(map[elements[child]]);
            foreach (var child in root.subNodes.Where(Changed))
            {
                if (elements.ContainsKey(child)) Merge(child, (XmlElement)map[elements[child]], map, newElements);
                else
                {
                    string path = copies.ContainsKey(child.sourceFilePath ?? "") ? child.sourceFilePath : copies.Keys.First();
                    CreateElement(child, copies[path].DocumentElement, newElements);
                }
            }
            var pending = new Dictionary<string, byte[]>();
            foreach (var pair in copies)
            {
                if (pair.Value.OuterXml == documents[pair.Key].OuterXml) continue;
                WorkspaceAccess.AssertWritable(pair.Key);
                if (!File.ReadAllBytes(pair.Key).SequenceEqual(originalBytes[pair.Key]))
                    throw new IOException("源文件已被其他程序修改，未保存：" + pair.Key);
                using (var stream = new MemoryStream())
                {
                    using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new System.Text.UTF8Encoding(false), Indent = false })) pair.Value.Save(writer);
                    pending[pair.Key] = stream.ToArray();
                }
            }
            var published = new List<string>();
            try
            {
                foreach (var pair in pending)
                    if (Tools.AtomicFile.WriteAllBytes(pair.Key, pair.Value)) published.Add(pair.Key);
            }
            catch
            {
                foreach (string path in published.AsEnumerable().Reverse()) File.Replace(Tools.AtomicFile.GetBackupPath(path), path, null, true);
                throw;
            }
            foreach (var pair in copies) documents[pair.Key] = pair.Value;
            foreach (var pair in pending) originalBytes[pair.Key] = pair.Value;
            foreach (var node in elements.Keys.ToList())
                if (map.ContainsKey(elements[node])) elements[node] = (XmlElement)map[elements[node]];
            foreach (var pair in newElements) elements[pair.Key] = pair.Value;
            CaptureBaseline(root, true);
            return pending.Count > 0;
        }
    }
}
