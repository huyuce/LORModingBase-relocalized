using LORModingBase.CustomExtensions;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;

namespace LORModingBase.DM
{
    /// <summary>
    /// Xml data management class
    /// </summary>
    [Serializable]
    public class XmlData
    {
        /// <summary>
        /// Current loaded xml file path
        /// </summary>
        public List<string> currentXmlFilePaths = new List<string>();
        /// <summary>
        /// Root xml data node
        /// </summary>
        public XmlDataNode rootDataNode = new XmlDataNode();

        private Dictionary<string, XmlDataNode> sourceRoots = new Dictionary<string, XmlDataNode>(StringComparer.OrdinalIgnoreCase);
        [NonSerialized]
        private XmlSourcePatch sourcePatch;

        public void CaptureVisualBaseline() { sourcePatch?.CaptureBaseline(rootDataNode); }



        /// <summary>
        /// Load xmlData from xml file or directory
        /// </summary>
        /// <param name="xmlPath">xml file path to load</param>
        public XmlData(string xmlPath)
        {
            // 如果是单个文件，且扩展名是 .txt 或 .xml
            if (File.Exists(xmlPath) &&
                (xmlPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
                 xmlPath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
            {
                LoadFromXmlFilePaths(new List<string> { xmlPath });
            }
            // 如果是目录，则从目录中加载多个文件
            else if (Directory.Exists(xmlPath))
            {
                var files = Directory
                    .GetFiles(xmlPath, "*", SearchOption.AllDirectories)
                    .Where(p =>
                        p.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                        p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                LoadFromXmlFilePaths(files);
            }
        }

        /// <summary>
        /// Load xmlData from multiple xml file
        /// </summary>
        /// <param name="xmlFilePaths">Multiple xml file path list</param>
        public XmlData(List<string> xmlFilePaths)
        {
            LoadFromXmlFilePaths(xmlFilePaths);
        }

        /// <summary>
        /// Load xmlData from multiple xml file
        /// </summary>
        /// <param name="xmlFilePaths">Multiple xml file path list</param>
        private void LoadFromXmlFilePaths(List<string> xmlFilePaths)
        {
            if (xmlFilePaths == null)
                return;

            // 🔹 只保留扩展名为 .xml 或 .txt 的文件
            xmlFilePaths = xmlFilePaths
                .Where(p =>
                    p.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                    p.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (string xmlPath in xmlFilePaths.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    XmlDocument document = new XmlDocument { PreserveWhitespace = true, XmlResolver = null };
                    using (var reader = XmlReader.Create(xmlPath, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) document.Load(reader);
                    if (!string.IsNullOrEmpty(Config.GetWorkspaceRelativePath(xmlPath)) && sourcePatch == null) sourcePatch = new XmlSourcePatch();
                    XmlDataNode root = LoadNodeData(document.DocumentElement);
                    if (currentXmlFilePaths.Count > 0 && root.name != rootDataNode.name)
                        throw new InvalidDataException("XML 根节点与同组文件不一致。");

                    foreach (XmlDataNode node in root.subNodes)
                        node.sourceFilePath = xmlPath;
                    sourceRoots.Add(xmlPath, root);
                    sourcePatch?.AddDocument(xmlPath, document);
                    currentXmlFilePaths.Add(xmlPath);
                    if (currentXmlFilePaths.Count == 1)
                    {
                        rootDataNode = new XmlDataNode(root.name, root.innerText, new Dictionary<string, string>(root.attribute));
                        rootDataNode.textSegments = root.textSegments;
                    }
                    rootDataNode.subNodes.AddRange(root.subNodes);
                }
                catch (Exception ex)
                {
                    if (!string.IsNullOrEmpty(Config.GetWorkspaceRelativePath(xmlPath)))
                        Config.WorkspaceLoaded = false;
                    throw new InvalidDataException("无法读取 XML，未保存任何更改：" + xmlPath + "\n" + ex.Message, ex);
                }
            }
            sourcePatch?.CaptureBaseline(rootDataNode);
        }


        /// <summary>
        /// Load xmlData from other XmlData base
        /// </summary>
        /// <param name="xmlFilePath">xml file path to load</param>
        public XmlData(XmlData xmlDataBase)
        {
            this.currentXmlFilePaths = new List<string>(xmlDataBase.currentXmlFilePaths);
            rootDataNode.name = xmlDataBase.rootDataNode.name;
            rootDataNode.attribute = new Dictionary<string, string>(xmlDataBase.rootDataNode.attribute);
        }



        /// <summary>
        /// Load xml datas
        /// </summary>
        private XmlDataNode LoadNodeData(XmlNode nodeToLoad)
        {
            XmlDataNode loadedXmlDataNode = new XmlDataNode();
            loadedXmlDataNode.name = nodeToLoad.NamespaceURI == nodeToLoad.OwnerDocument.DocumentElement.NamespaceURI
                ? nodeToLoad.LocalName : nodeToLoad.Name;
            sourcePatch?.AddElement(loadedXmlDataNode, (XmlElement)nodeToLoad);
            loadedXmlDataNode.textSegments = new List<string> { "" };

            if(nodeToLoad.Attributes != null)
                foreach (XmlAttribute attribute in nodeToLoad.Attributes)
                    loadedXmlDataNode.attribute[attribute.Name] = attribute.Value;

            if(nodeToLoad.ChildNodes != null)
                foreach(XmlNode childNode in nodeToLoad.ChildNodes)
                {
                    if (childNode.NodeType == XmlNodeType.Text || childNode.NodeType == XmlNodeType.CDATA
                        || childNode.NodeType == XmlNodeType.SignificantWhitespace)
                    {
                        loadedXmlDataNode.innerText += childNode.Value;
                        loadedXmlDataNode.textSegments[loadedXmlDataNode.textSegments.Count - 1] += childNode.Value;
                    }
                    else if (childNode.NodeType == XmlNodeType.Element)
                    {
                        loadedXmlDataNode.subNodes.Add(LoadNodeData(childNode));
                        loadedXmlDataNode.textSegments.Add("");
                    }
                }

            return loadedXmlDataNode;
        }
    

        /// <summary>
        /// Save xml datas
        /// </summary>
        /// <param name="dataFilePath">path to save data</param>
        public void SaveNodeData(string dataFilePath)
        {
            if (ExternalModWorkspace.IsCurrent && currentXmlFilePaths.Any(path => !string.IsNullOrEmpty(Config.GetWorkspaceRelativePath(path))))
            {
                WorkspaceAccess.AssertWritable(currentXmlFilePaths[0]);
                sourcePatch.Save(rootDataNode);
                return;
            }
            if (ExternalModWorkspace.IsCurrent && !HasContent(rootDataNode)) return;
            if (WorkspaceAccess.IsExternal) return;
            dataFilePath = Path.GetFullPath(dataFilePath);
            Dictionary<string, XmlDataNode> documents = new Dictionary<string, XmlDataNode>(StringComparer.OrdinalIgnoreCase);
            if (sourceRoots.Count > 1 && sourceRoots.ContainsKey(dataFilePath))
            {
                foreach (KeyValuePair<string, XmlDataNode> source in sourceRoots)
                {
                    XmlDataNode root = new XmlDataNode(source.Value.name, source.Value.innerText, source.Value.attribute);
                    root.subNodes = rootDataNode.subNodes.Where(node =>
                        string.Equals(node.sourceFilePath, source.Key, StringComparison.OrdinalIgnoreCase)
                        || (source.Key.Equals(dataFilePath, StringComparison.OrdinalIgnoreCase)
                            && !sourceRoots.ContainsKey(node.sourceFilePath ?? ""))).ToList();
                    documents.Add(source.Key, root);
                }
            }
            else
                documents.Add(dataFilePath, rootDataNode);

            Dictionary<string, byte[]> serialized = new Dictionary<string, byte[]>();
            foreach (KeyValuePair<string, XmlDataNode> document in documents)
            {
                using (MemoryStream stream = new MemoryStream())
                {
                    using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings { Indent = true }))
                    {
                        writer.WriteStartDocument();
                        MakeEachNodeData(writer, document.Value);
                        writer.WriteEndDocument();
                    }
                    serialized.Add(document.Key, stream.ToArray());
                }
            }
            List<KeyValuePair<string, bool>> published = new List<KeyValuePair<string, bool>>();
            try
            {
                foreach (KeyValuePair<string, byte[]> document in serialized)
                {
                    bool existed = File.Exists(document.Key);
                    if (Tools.AtomicFile.WriteAllBytes(document.Key, document.Value))
                        published.Add(new KeyValuePair<string, bool>(document.Key, existed));
                }
            }
            catch
            {
                foreach (KeyValuePair<string, bool> document in published.AsEnumerable().Reverse())
                {
                    if (document.Value)
                        File.Replace(Tools.AtomicFile.GetBackupPath(document.Key), document.Key, null, true);
                    else
                        File.Delete(document.Key);
                }
                throw;
            }
        }

        private static bool HasContent(XmlDataNode node)
        {
            return node.subNodes.Any(child => child.attribute.Count > 0 || !string.IsNullOrEmpty(child.innerText) || HasContent(child));
        }

        /// <summary>
        /// Make each node data from writer
        /// </summary>
        /// <param name="writer">Writer to use</param>
        /// <param name="xmlDataNodeToUse">XmlDataNode that converted to string by writer</param>
        private void MakeEachNodeData(XmlWriter writer, XmlDataNode xmlDataNodeToUse)
        {
            writer.WriteStartElement(xmlDataNodeToUse.name);

            foreach (KeyValuePair<string, string> attributeKeyPair in xmlDataNodeToUse.attribute)
            {
                string[] parts = attributeKeyPair.Key.Split(':');
                if (parts.Length == 2)
                    writer.WriteAttributeString(parts[0], parts[1], null, attributeKeyPair.Value);
                else
                    writer.WriteAttributeString(attributeKeyPair.Key, attributeKeyPair.Value);
            }

            List<string> segments = xmlDataNodeToUse.textSegments;
            if (segments != null && segments.Count == xmlDataNodeToUse.subNodes.Count + 1
                && string.Concat(segments) == xmlDataNodeToUse.innerText)
            {
                for (int index = 0; index < segments.Count; index++)
                {
                    writer.WriteString(segments[index]);
                    if (index < xmlDataNodeToUse.subNodes.Count)
                        MakeEachNodeData(writer, xmlDataNodeToUse.subNodes[index]);
                }
                writer.WriteEndElement();
                return;
            }

            if (!string.IsNullOrEmpty(xmlDataNodeToUse.innerText))
                writer.WriteString(xmlDataNodeToUse.innerText);

            xmlDataNodeToUse.subNodes.ForEachSafe((XmlDataNode xmlDataNode) =>
            {
                MakeEachNodeData(writer, xmlDataNode);
            });

            writer.WriteEndElement();
        }
    }

    /// <summary>
    /// Each xml node in XmlData
    /// </summary>
    [Serializable]
    public class XmlDataNode
    {
        /// <summary>
        /// Node name
        /// </summary>
        public string name = "";
        /// <summary>
        /// Inner text of Xml Data Node
        /// </summary>
        public string innerText = "";

        /// <summary>
        /// Attributes in node
        /// </summary>
        public Dictionary<string, string> attribute = new Dictionary<string, string>();
        /// <summary>
        /// Sub node list
        /// </summary>
        public List<XmlDataNode> subNodes = new List<XmlDataNode>();

        internal string sourceFilePath;
        internal List<string> textSegments;


        #region XmlDataNode constructor
        public XmlDataNode() {}

        /// <summary>
        /// Make new xml data node with name
        /// </summary>
        /// <param name="name">Name to set</param>
        public XmlDataNode(string name)
        {
            this.name = name;
        }

        /// <summary>
        /// Make new xml data with innerText
        /// </summary>
        /// <param name="name">Name to set</param>
        /// <param name="innerText">Inner text to set</param>
        public XmlDataNode(string name, string innerText)
        {
            this.name = name;
            this.innerText = innerText;
        }

        /// <summary>
        /// Make new xml data node with name, attribute
        /// </summary>
        /// <param name="name">Name to set</param>
        /// <param name="attributeName">Attribute name to set</param>
        /// <param name="attributeValue">Attribute value to set</param>
        public XmlDataNode(string name, string attributeName, string attributeValue)
        {
            this.name = name;
            attribute[attributeName] = attributeValue;
        }

        /// <summary>
        /// Make new data node with name, attribute dictionary
        /// </summary>
        /// <param name="name">Name to set</param>
        /// <param name="attribute">Attribute dictionary to use</param>
        public XmlDataNode(string name, Dictionary<string, string> attribute)
        {
            this.name = name;
            if(attribute != null)
                this.attribute = attribute;
        }

        /// <summary>
        /// Make new data node with name, attribute dictionary
        /// </summary>
        /// <param name="name">Name to set</param>
        /// <param name="innerText">InnerText to set</param>
        /// <param name="attribute">Attribute dictionary to use</param>
        public XmlDataNode(string name, string innerText, Dictionary<string, string> attribute)
        {
            this.name = name;
            this.innerText = innerText;
            if (attribute != null)
                this.attribute = attribute;
        }
        #endregion

        #region Search nodes functions
        /// <summary>
        /// Action multiple xml data node
        /// </summary>
        /// <param name="nameToSearch">Name to search</param>
        /// <param name="actionXmlDataNode">Action multiple xml data</param>
        public void ActionXmlDataNodesByPath(string path, Action<XmlDataNode> actionXmlDataNode)
        {
            if (string.IsNullOrEmpty(path)) return;

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                }).ForEachSafe((XmlDataNode xmlDataNode) => {
                    xmlDataNode.ActionXmlDataNodesByPath(String.Join("/", NAME_LIST.Skip(1)), actionXmlDataNode);
                });
            }
            else
            {
                subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                }).ForEachSafe((XmlDataNode xmlDataNode) => {
                    actionXmlDataNode(xmlDataNode);
                });
            }
        }

        /// <summary>
        /// Action multiple xml data node if not null
        /// </summary>
        /// <param name="nodeName">Name to search</param>
        /// <param name="attributeName">Attribute name to search</param>
        /// <param name="attributeValue">Attribute value to search</param>
        /// <param name="actionXmlDataNode">Action single xml data node if not null</param>
        public void ActionXmlDataNodesByAttributeWithPath(string path, string attributeName, string attributeValue, Action<XmlDataNode> actionXmlDataNode)
        {
            ActionXmlDataNodesByPath(path, (XmlDataNode searchedNode) =>
            {
                if (searchedNode.attribute.ContainsKey(attributeName)
                  && searchedNode.attribute[attributeName] == attributeValue)
                    actionXmlDataNode(searchedNode);
            });
        }

        /// <summary>
        /// Get multiple xml data node
        /// </summary>
        /// <param name="path">XmlDataNode path to search</param>
        /// <param name="foundXmlDataNodes">Rollback para</param>
        /// <returns>Searched xml data nodes</returns>
        public List<XmlDataNode> GetXmlDataNodesByPath(string path, List<XmlDataNode> foundXmlDataNodes = null)
        {
            if (string.IsNullOrEmpty(path)) return null;

            if(foundXmlDataNodes == null)
                foundXmlDataNodes = new List<XmlDataNode>();

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                }).ForEachSafe((XmlDataNode xmlDataNode) => {
                    xmlDataNode.GetXmlDataNodesByPath(String.Join("/", NAME_LIST.Skip(1)), foundXmlDataNodes);
                });
            }
            else
                foundXmlDataNodes.AddRange(subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                }));

            return foundXmlDataNodes;
        }

        /// <summary>
        /// Get multiple xml data node
        /// </summary>
        /// <param name="path">XmlDataNode path to search</param>
        /// <param name="innerTextToCheck">Inner text to check</param>
        /// <param name="attributeToCheck">Attribute dic to check</param>
        /// <param name="foundXmlDataNodes">Rollback para</param>
        /// <returns>Searched xml data nodes</returns>
        public List<XmlDataNode> GetXmlDataNodesByPathWithXmlInfo(string path, string innerTextToCheck = "", 
            Dictionary<string, string> attributeToCheck = null, List<XmlDataNode> foundXmlDataNodes = null)
        {
            if (string.IsNullOrEmpty(path)) return null;

            if (foundXmlDataNodes == null)
                foundXmlDataNodes = new List<XmlDataNode>();

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                }).ForEachSafe((XmlDataNode xmlDataNode) => {
                    xmlDataNode.GetXmlDataNodesByPathWithXmlInfo(String.Join("/", NAME_LIST.Skip(1)),
                        innerTextToCheck, attributeToCheck, foundXmlDataNodes);
                });
            }
            else
                foundXmlDataNodes.AddRange(subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    if (xmlDataNode.name != NAME_LIST[0])
                        return false;

                    if (!string.IsNullOrEmpty(innerTextToCheck) && attributeToCheck == null)
                        return xmlDataNode.innerText == innerTextToCheck;
                    else if ((!string.IsNullOrEmpty(innerTextToCheck) && attributeToCheck != null)
                          && (xmlDataNode.innerText == innerTextToCheck))
                    {
                        bool attritubteCheck = true;
                        attributeToCheck.ForEachKeyValuePairSafe((string atName, string atValue) =>
                        {
                            if (xmlDataNode.attribute.ContainsKey(atName)
                               && xmlDataNode.attribute[atName] != atValue)
                                attritubteCheck = false;
                            else if (!xmlDataNode.attribute.ContainsKey(atName))
                                attritubteCheck = false;
                        });
                        return attritubteCheck;
                    }
                    else if (string.IsNullOrEmpty(innerTextToCheck) && attributeToCheck != null)
                    {
                        bool attritubteCheck = true;
                        attributeToCheck.ForEachKeyValuePairSafe((string atName, string atValue) =>
                        {
                            if (xmlDataNode.attribute.ContainsKey(atName)
                               && xmlDataNode.attribute[atName] != atValue)
                                attritubteCheck = false;
                            else if (!xmlDataNode.attribute.ContainsKey(atName))
                                attritubteCheck = false;
                        });
                        return attritubteCheck;
                    }
                    else
                        return true;
                }));

            return foundXmlDataNodes;
        }

        /// <summary>
        /// Returns whether given path with attriubte is exists
        /// </summary>
        /// <param name="path">XmlDataNode path to search</param>
        /// <param name="innerTextToCheck">Inner text to check</param>
        /// <param name="attributeToCheck">Attribute dic to check</param>
        /// <returns>If exists, return true. Else, return false</returns>
        public bool CheckIfGivenPathWithXmlInfoExists(string path, string innerTextToCheck = "",
            Dictionary<string, string> attributeToCheck = null)
        {
            return GetXmlDataNodesByPathWithXmlInfo(path, innerTextToCheck, attributeToCheck).Count > 0;
        }
        #endregion

        #region Getting data functions
        /// <summary>
        /// Get inner text by searched name node if not null or empty
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="defaultText">Default text if given node is null or empty</param>
        /// <returns>Searched text</returns>
        public string GetInnerTextByPath(string path, string defaultText = "")
        {
            if (string.IsNullOrEmpty(path)) return null;

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                    return foundXmlDataNode.GetInnerTextByPath(String.Join("/", NAME_LIST.Skip(1)), defaultText);
                else
                    return defaultText;
            }
            else
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                    return foundXmlDataNode.innerText;
                else
                    return defaultText;
            }
        }

        /// <summary>
        /// Action if given path has inner text
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="actionForInnerText">Action for not empty innertext</param>
        public void ActionIfInnertTextIsNotNullOrEmpty(string path, Action<string> actionForInnerText)
        {
            string SEARCHED_TEXT = GetInnerTextByPath(path);
            if (!string.IsNullOrEmpty(SEARCHED_TEXT))
                actionForInnerText(SEARCHED_TEXT);
        }


        /// <summary>
        /// Get inner text by searched attribute node if not null or empty
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="attributeName">Attribute name to search</param>
        /// <param name="attributeValue">Attribute value to search</param>
        /// <param name="defaultText">Default text if given node is null or empty</param>
        /// <returns></returns>
        public string GetInnerTextByAttributeWithPath(string path, string attributeName, string attributeValue, string defaultText = "")
        {
            if (string.IsNullOrEmpty(path)) return null;

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                    return foundXmlDataNode.GetInnerTextByAttributeWithPath(String.Join("/", NAME_LIST.Skip(1)), attributeName, attributeValue, defaultText);
                else
                    return defaultText;
            }
            else
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0]
                      && xmlDataNode.attribute.ContainsKey(attributeName)
                        && xmlDataNode.attribute[attributeName] == attributeValue;
                });
                if (foundXmlDataNode != null)
                    return foundXmlDataNode.innerText;
                else
                    return defaultText;
            }
        }

        /// <summary>
        /// Action if given path has inner text
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="attributeName">Attribute name to search</param>
        /// <param name="attributeValue">Attribute value to search</param>
        /// <param name="actionForInnerText">Action for not empty innertext</param>
        public void ActionIfInnertTextIsNotNullOrEmptyWithAttribute(string path, string attributeName, string attributeValue, Action<string> actionForInnerText)
        {
            string SEARCHED_TEXT = GetInnerTextByAttributeWithPath(path, attributeName, attributeValue);
            if (!string.IsNullOrEmpty(SEARCHED_TEXT))
                actionForInnerText(SEARCHED_TEXT);
        }


        /// <summary>
        /// Get innner text value safely
        /// </summary>
        /// <param name="defaultText">Default value if string is empty</param>
        /// <returns>Innertext</returns>
        public string GetInnerTextSafe(string defaultText = "")
        {
            return string.IsNullOrEmpty(innerText) ? defaultText : innerText;
        }

        /// <summary>
        /// Get attribute text value safely
        /// </summary>
        /// <param name="attributeName">Attribute name to use</param>
        /// <param name="defaultText">Default value if string is empty</param>
        /// <returns>Attribute text</returns>
        public string GetAttributesSafe(string attributeName, string defaultText = "")
        {
            if (!attribute.ContainsKey(attributeName) || string.IsNullOrEmpty(attribute[attributeName]))
                return defaultText;
            else
                return attribute[attributeName];
        }
        #endregion

        #region Setting data functions
        /// <summary>
        /// Set inner text by paths (If not exist, make new XmlData)
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="valueToSet">Value to set</param>
        /// <returns>Edited XmlDataNode</returns>
        public XmlDataNode SetXmlInfoByPath(string path, string valueToSet = "", Dictionary<string, string> attributePairsToSet = null)
        {
            if (string.IsNullOrEmpty(path)) return null;

            List<string> NAME_LIST = path.Split('/').ToList();
            if(NAME_LIST.Count > 1)
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                    return foundXmlDataNode.SetXmlInfoByPath(String.Join("/", NAME_LIST.Skip(1)), valueToSet, attributePairsToSet);
                else
                {
                    XmlDataNode createdXmlDataNode = new XmlDataNode(NAME_LIST[0]);
                    subNodes.Add(createdXmlDataNode);
                    return createdXmlDataNode.SetXmlInfoByPath(String.Join("/", NAME_LIST.Skip(1)), valueToSet, attributePairsToSet);
                }
            }
            else
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                {
                    foundXmlDataNode.innerText = valueToSet;
                    attributePairsToSet.ForEachKeyValuePairSafe((string atName, string atValue) => {
                        foundXmlDataNode.attribute[atName] = atValue;
                    });
                    MainWindow.mainWindow?.UpdateDebugInfo();
                    return foundXmlDataNode;
                }
                else
                {
                    XmlDataNode createdXmlDataNode = new XmlDataNode(NAME_LIST[0], valueToSet, attributePairsToSet);
                    subNodes.Add(createdXmlDataNode);
                    MainWindow.mainWindow?.UpdateDebugInfo();
                    return createdXmlDataNode;
                }
            }
        }

        /// <summary>
        /// Set inner text by paths. But, if valueToSet is empty, It remove the given path
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="valueToSet">Value to set</param>
        /// <param name="attributePairsToSet"></param>
        public void SetXmlInfoByPathAndEmptyWillRemove(string path, string valueToSet = "", Dictionary<string, string> attributePairsToSet = null)
        {
            if (string.IsNullOrEmpty(valueToSet))
                RemoveXmlInfosByPath(path, deleteOnce: true);
            else
                SetXmlInfoByPath(path, valueToSet, attributePairsToSet);
        }

        /// <summary>
        /// Add new XmlInfoData
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="valueToSet">Value to set</param>
        /// <returns>Created XmlDataNode</returns>
        public XmlDataNode AddXmlInfoByPath(string path, string valueToSet = "", Dictionary<string, string> attributePairsToSet = null)
        {
            if (string.IsNullOrEmpty(path)) return null;

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                    return foundXmlDataNode.AddXmlInfoByPath(String.Join("/", NAME_LIST.Skip(1)), valueToSet, attributePairsToSet);
                else
                {
                    XmlDataNode createdXmlDataNode = new XmlDataNode(NAME_LIST[0]);
                    subNodes.Add(createdXmlDataNode);
                    return createdXmlDataNode.AddXmlInfoByPath(String.Join("/", NAME_LIST.Skip(1)), valueToSet, attributePairsToSet);
                }
            }
            else
            {
                XmlDataNode createdXmlDataNode = new XmlDataNode(NAME_LIST[0], valueToSet, attributePairsToSet);
                subNodes.Add(createdXmlDataNode);
                MainWindow.mainWindow?.UpdateDebugInfo();
                return createdXmlDataNode;
            }
        }
       
        /// <summary>
        /// Make empty node if not exists
        /// </summary>
        /// <param name="path">Node to create</param>
        /// <returns>Created empty node</returns>
        public XmlDataNode MakeEmptyNodeGivenPathIfNotExist(string path)
        {
            return SetXmlInfoByPath(path);
        }
        #endregion

        #region Removing data functions
        /// <summary>
        /// Delete xml data node from path if exists
        /// </summary>
        /// <param name="path">XmlData path</param>
        /// <param name="innerTextToCheck">Inner text to check</param>
        /// <param name="attributeToCheck">Attribute dic to check</param>
        /// <param name="deleteOnce">If it true, Delete only first found XmlDataNode</param>
        public void RemoveXmlInfosByPath(string path, string innerTextToCheck = "", Dictionary<string, string> attributeToCheck = null, bool deleteOnce = false)
        {
            if (string.IsNullOrEmpty(path)) return;

            List<string> NAME_LIST = path.Split('/').ToList();
            if (NAME_LIST.Count > 1)
            {
                XmlDataNode foundXmlDataNode = subNodes.Find((XmlDataNode xmlDataNode) =>
                {
                    return xmlDataNode.name == NAME_LIST[0];
                });
                if (foundXmlDataNode != null)
                    foundXmlDataNode.RemoveXmlInfosByPath(String.Join("/", NAME_LIST.Skip(1)), innerTextToCheck, attributeToCheck, deleteOnce);
            }
            else
            {
                List<XmlDataNode> foundNodesToRemove = subNodes.FindAll((XmlDataNode xmlDataNode) =>
                {
                    if (xmlDataNode.name != NAME_LIST[0])
                        return false;

                    if (!string.IsNullOrEmpty(innerTextToCheck) && attributeToCheck == null)
                        return xmlDataNode.innerText == innerTextToCheck;
                    else if ((!string.IsNullOrEmpty(innerTextToCheck) && attributeToCheck != null)
                          && (xmlDataNode.innerText == innerTextToCheck))
                    {
                        bool attritubteCheck = true;
                        attributeToCheck.ForEachKeyValuePairSafe((string atName, string atValue) =>
                        {
                            if (xmlDataNode.attribute.ContainsKey(atName)
                               && xmlDataNode.attribute[atName] != atValue)
                                attritubteCheck = false;
                            else if (!xmlDataNode.attribute.ContainsKey(atName))
                                attritubteCheck = false;
                        });
                        return attritubteCheck;
                    }
                    else if (string.IsNullOrEmpty(innerTextToCheck) && attributeToCheck != null)
                    {
                        bool attritubteCheck = true;
                        attributeToCheck.ForEachKeyValuePairSafe((string atName, string atValue) =>
                        {
                            if (xmlDataNode.attribute.ContainsKey(atName)
                               && xmlDataNode.attribute[atName] != atValue)
                                attritubteCheck = false;
                            else if (!xmlDataNode.attribute.ContainsKey(atName))
                                attritubteCheck = false;
                        });
                        return attritubteCheck;
                    }
                    else
                        return true;
                });

                if (deleteOnce && foundNodesToRemove.Count > 0)
                    subNodes.Remove(foundNodesToRemove[0]);
                else if(!deleteOnce)
                    foundNodesToRemove.ForEachSafe((XmlDataNode xmlDataToRemove) =>
                    {
                        subNodes.Remove(xmlDataToRemove);
                    });
                MainWindow.mainWindow?.UpdateDebugInfo();
            }
        }
        #endregion

        #region Extra data functions
        /// <summary>
        /// Copy XmlDataNode and return it
        /// </summary>
        /// <returns>Copied XmlDataNode</returns>
        public XmlDataNode Copy()
        {
            return Tools.DeepCopy.DeepClone(this);
        }
        #endregion
    }
}
