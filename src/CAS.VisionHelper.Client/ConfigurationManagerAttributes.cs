using System;
using BepInEx.Configuration;

namespace CAS.VisionHelper.Client
{
    /// <summary>
    /// 交给 BepInEx ConfigurationManager 的配置元数据。
    ///
    /// 【为什么用"鸭子类型"而不是继承】
    ///   本机装的是 SPTushonka 的 IL2CPP 版 ConfigurationManager 19.0.0。反汇编它的
    ///   SettingEntryBase.SetFromAttributes 可以看到，它对 ConfigDescription.Tags 里每个
    ///   元素做的是：
    ///
    ///       if (attrib.GetType().Name != "ConfigurationManagerAttributes") continue;
    ///       var fields = attrib.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public);
    ///       ... 按字段名映射到 SettingEntryBase 的同名属性 ...
    ///
    ///   即：**只认类型名 + 公有实例字段名**，不要求继承任何类型，也不看命名空间。
    ///   所以本类必须正好叫 ConfigurationManagerAttributes，字段名与
    ///   SettingEntryBase 的属性名一一对应。
    ///
    /// 【CustomDrawer 的类型不能改】
    ///   SettingEntryBase.CustomDrawer 是 Action&lt;ConfigEntryBase&gt;，属性匹配后是直接
    ///   赋值过去的，因此这里也必须是这个类型（而不是 Action&lt;SettingEntryBase&gt;，
    ///   后者虽然该分支也支持，但需要引用 ConfigurationManager.dll 才能声明）。
    /// </summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public string DispName;
        public string Description;
        public string Category;
        public int? Order;
        public bool? IsAdvanced;
        public bool? Browsable;
        public bool? ShowRangeAsPercent;

        /// <summary>
        /// 自定义绘制：ConfigurationManager 调用它**替代**默认的值控件。
        /// 参数是这条配置本身（ConfigSettingEntry.Entry）。
        /// </summary>
        public Action<ConfigEntryBase> CustomDrawer;
    }
}
