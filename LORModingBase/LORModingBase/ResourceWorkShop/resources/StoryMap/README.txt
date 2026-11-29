原版故事线地图参照数据

来源：本机 Library Of Ruina，Steam build 7742057（Unity 2019.3.15f1）。
坐标：sharedassets2.assets 中 UIStoryProgressPanel.iconList / chapterIconList。
图标：level2 中 UISpriteDataManager.StoryIcons；仅保留 icon 勾线底层，不使用 iconGlow。
尺寸：Sprite.m_Rect / m_PixelsToUnits、Canvas.referencePixelsPerUnit=100，以及节点至图标的各级 RectTransform 缩放。
导出：按Sprite.textureRectOffset还原m_Rect范围的透明边缘；保留原像素，不进行拉伸或重采样。
位置：将各章节容器下的节点换算到同一地图坐标系；Layers.X/Y 保留图标相对节点原点的偏移。

Coordinates.json 包含42个原版故事线节点和7个章节图标。
迷你地图统一缩放为20%；X、Y、图标宽高、中心偏移均乘同一个比例，不单独压缩任何轴。
原版第一节点图标的最终尺寸为179.2×179.2游戏单位，图标中心相对节点原点为(0,145)。
自定义图标在生成DLL时将长边归一为原版256像素大小，再沿用节点的0.7倍缩放。

章节节点原点Y：传闻=-100、都市怪谈=1425、都市传说=2525、都市恶疾=3300、
都市梦魇=4200、都市之星=5100、杂质=6300。章节图标自身的中心偏移见Layers。
节点原点范围：X=-650～650，Y=250～7745。编辑范围另外留有左右及上下空白。

这些参照资源已随编辑器附带；使用迷你地图不需要额外安装Python、Unity或解包工具。
