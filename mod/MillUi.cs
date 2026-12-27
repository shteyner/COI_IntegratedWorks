using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Mafi;
using Mafi.Base.Prototypes.Trains;
using Mafi.Collections;
using Mafi.Core.Entities;
using Mafi.Core.Entities.Static;
using Mafi.Core.Factory.Machines;
using Mafi.Core.Products;
using Mafi.Core.Prototypes;
using Mafi.Core.Research;
using Mafi.Core.Syncers;
using Mafi.Localization;
using Mafi.Unity.Ui;
using Mafi.Unity.Ui.Library;
using Mafi.Unity.Ui.Library.Inspectors;
using Mafi.Unity.UiToolkit;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;
using Mafi.Unity.UiToolkit.Library.FloatingPanel;

namespace IntegratedWorks;

/// <summary>Every text of our panels; the translations are in Translations/(language).json.</summary>
internal static class MillStrings {
    private const string P = "IntegratedWorks.";
    internal static readonly LocStr WorksName = Loc.Str(P + "Works__name", "Steel mill", "name of a building");
    internal static readonly LocStr WorksDesc = Loc.Str(P + "Works__desc",
        "Eight complete lines under one roof: blast furnaces, oxygen furnaces, casters and air separation, with stores for everything. A train station fits under the roof. Iron ore has to come crushed, or the mill gets its own crushers: they are one of the systems that can be added in its window at any time. Their place is the yard behind the mill.", "description of a building");
    internal static readonly LocStr CopperName = Loc.Str(P + "CopperWorks__name", "Copper mill", "name of a building");
    internal static readonly LocStr CopperDesc = Loc.Str(P + "CopperWorks__desc",
        "Eight complete lines under one roof: furnaces, casting wheels and electrolysis, with stores for everything. A train station fits under the roof. The electrolysis works with acid, or with water and a fifth less copper. Copper ore has to come crushed, or the mill gets its own crushers: they are one of the systems that can be added in its window at any time. Their place is the yard behind the mill.", "description of a building");
    internal static readonly LocStr Systems = Loc.Str(P + "Systems", "Additional systems", "title of a panel in the window of a mill: systems that can be added to the building");
    internal static readonly LocStr SystemsTooltip = Loc.Str(P + "Systems__tooltip",
        "Every button has a system built or taken down again. The mill keeps working while the materials are on their way. What the mill holds of a product it no longer needs is lost.", "explains the panel 'Additional systems'");
    internal static readonly LocStr On = Loc.Str(P + "SystemOn", "Built", "state of a system of the steel mill; short");
    internal static readonly LocStr Coming = Loc.Str(P + "SystemComing", "Under construction", "state of a system of the steel mill; short");
    internal static readonly LocStr Going = Loc.Str(P + "SystemGoing", "Being taken down", "state of a system of the steel mill; short");
    internal static readonly LocStr Off = Loc.Str(P + "SystemOff", "Not built", "state of a system of the steel mill; short");
    internal static readonly LocStr NeedsCleaning = Loc.Str(P + "NeedsCleaning", "Needs exhaust cleaning", "state of the electrode production of a steel mill: it cannot be built without the exhaust cleaning; short");
    internal static readonly LocStr NeedsResearch = Loc.Str(P + "NeedsResearch", "Not researched", "state of a system of a mill: it cannot be built before a certain research; short");
    internal static readonly LocStr1 ResearchFor = Loc.Str1(P + "ResearchFor", "Needs the research \"{0}\".", "why a system of a mill cannot be built yet, {0} is the title of a research in the research tree");
    internal static readonly LocStr ResearchName = Loc.Str(P + "Research__name", "Integrated mills", "title of a research node: large buildings that hold all of the steel or copper production");
    internal static readonly LocStr ResearchDesc = Loc.Str(P + "Research__desc",
        "All of the steel or copper production in a single building, with a train station under its roof. Made for large islands. More systems for the mills, such as exhaust cleaning or arc furnaces, come with later research.", "description of the research 'Integrated mills'");
    internal static readonly LocStr1 ForMills = Loc.Str1(P + "ForMills", "Mills: {0}", "what a research brings for the steel mill and the copper mill, {0} is the name of a system, for example 'Mills: Exhaust cleaning'");
    private static readonly LocStr s_cleaning = Loc.Str(P + "Cleaning", "Exhaust cleaning", "name of a system of the steel mill: a bag filter and a scrubber; short");
    private static readonly LocStr s_cleaningTooltip = Loc.Str(P + "Cleaning__tooltip",
        "A bag filter and a scrubber for the exhaust of all lines. A fifth of the pollution is left and sulfur is won. Takes more water, electricity and workers.", "explains the system 'Exhaust cleaning' of the steel mill");
    private static readonly LocStr s_electrodes = Loc.Str(P + "Electrodes", "Electrode production", "name of a system of the steel mill: makes graphite out of carbon dioxide; short");
    private static readonly LocStr s_electrodesTooltip = Loc.Str(P + "Electrodes__tooltip",
        "Makes graphite out of the carbon dioxide the scrubber leaves, so no pollution is left at all. Arc furnaces of the mill use the graphite first. Cannot work without exhaust cleaning.", "explains the system 'Electrode production' of the steel mill");
    private static readonly LocStr s_arc = Loc.Str(P + "ArcFurnaces", "Arc furnaces", "name of a system of the steel mill: electric arc furnaces instead of the blast furnaces; short");
    private static readonly LocStr s_arcTooltip = Loc.Str(P + "ArcFurnaces__tooltip",
        "Eight electric arc furnaces take the place of the blast furnaces. No coal is needed and there is a third less exhaust, but the furnaces take 48 MW, graphite and more water. The modules of the station that brought coal are replaced to bring graphite. Scrap needs less electricity than ore.", "explains the system 'Arc furnaces' of the steel mill");
    private static readonly LocStr s_heat = Loc.Str(P + "Heat", "Heat recovery", "name of a system of the steel mill: a boiler and a turbine on the hot gas; short");
    private static readonly LocStr s_heatTooltip = Loc.Str(P + "Heat__tooltip",
        "A boiler on the hot gas and a turbine cover about 6 MW of the electricity the mill needs, with arc furnaces about 9 MW. The mill gives nothing back to the grid.", "explains the system 'Heat recovery' of the steel mill");
    private static readonly LocStr s_cooling = Loc.Str(P + "Cooling", "Cooling tower", "name of a system of the steel mill; short");
    private static readonly LocStr s_coolingTooltip = Loc.Str(P + "Cooling__tooltip",
        "Water of the casters and the steam of all other systems go round through a cooling tower: the mill takes only a quarter of the water.", "explains the system 'Cooling tower' of the steel mill");
    private static readonly LocStr s_crushing = Loc.Str(P + "Crushing", "Ore crushing", "name of a system of the steel mill; short");
    private static readonly LocStr s_crushingTooltip = Loc.Str(P + "Crushing__tooltip",
        "The mill takes plain iron ore and crushes it itself; without this system the ore has to come crushed. The modules of the station that bring ore change over by themselves. Takes 2 MW, nothing while the mill works with scrap.", "explains the system 'Ore crushing' of the steel mill");
    private static readonly LocStr s_automation = Loc.Str(P + "Automation", "Automation", "name of a system of the steel mill: computers take the work of people; short");
    private static readonly LocStr s_automationTooltip = Loc.Str(P + "Automation__tooltip",
        "Computers run the lines: 120 workers fewer for 60 TFlops of computing. Without computing the mill stands still.", "explains the system 'Automation' of the steel mill");

    private static readonly LocStr s_arcCopper = Loc.Str(P + "ArcFurnacesCopper__tooltip",
        "Eight electric arc furnaces take the place of the blast furnaces. No coal is needed and only a third of the exhaust is left, but the furnaces take 48 MW, graphite and water. The modules of the station that brought coal are replaced to bring graphite. Scrap needs less electricity than ore.", "explains the system 'Arc furnaces' of the copper mill");
    private static readonly LocStr s_heatCopper = Loc.Str(P + "HeatCopper__tooltip",
        "A boiler on the hot gas and a turbine cover about 3 MW of the electricity the mill needs, with arc furnaces about 6 MW. The mill gives nothing back to the grid.", "explains the system 'Heat recovery' of the copper mill");
    private static readonly LocStr s_coolingCopper = Loc.Str(P + "CoolingCopper__tooltip",
        "Water of the arc furnaces and of the exhaust cleaning goes round through a cooling tower: they take only a quarter of it. The water of the electrolysis and of the acid is used up, so the tower is of no use without arc furnaces or exhaust cleaning.", "explains the system 'Cooling tower' of the copper mill");
    private static readonly LocStr s_crushingCopper = Loc.Str(P + "CrushingCopper__tooltip",
        "The mill takes plain copper ore and crushes it itself; without this system the ore has to come crushed. The modules of the station that bring ore change over by themselves. Takes 2 MW, nothing while the mill works with scrap.", "explains the system 'Ore crushing' of the copper mill");
    private static readonly LocStr s_acid = Loc.Str(P + "Acid", "Acid from sulfur", "name of a system of the copper mill: makes acid for the electrolysis; short");
    private static readonly LocStr s_acidTooltip = Loc.Str(P + "Acid__tooltip",
        "Makes all the acid of the electrolysis out of sulfur and water. Sulfur from the exhaust cleaning is used first. One module of the station changes over to sulfur, and the one for acid to water.", "explains the system 'Acid from sulfur' of the copper mill");
    private static readonly LocStr s_storage = Loc.Str(P + "Storage", "Extended storage", "name of a system of a mill: higher silos; short");
    private static readonly LocStr s_storageTooltip = Loc.Str(P + "Storage__tooltip",
        "Higher towers for ore and slag and a higher hall for the finished product: 6000 of each instead of 3000. All other stores stay as they are.", "explains the system 'Extended storage' of a mill");

    internal static (LocStr name, LocStr about) Of(MillOption option, bool isCopper) {
        switch (isCopper ? option : MillOption.None) {
            case MillOption.Arc: return (s_arc, s_arcCopper);
            case MillOption.Heat: return (s_heat, s_heatCopper);
            case MillOption.Cooling: return (s_cooling, s_coolingCopper);
            case MillOption.Crushing: return (s_crushing, s_crushingCopper);
        }
        switch (option) {
            case MillOption.Cleaning: return (s_cleaning, s_cleaningTooltip);
            case MillOption.Electrodes: return (s_electrodes, s_electrodesTooltip);
            case MillOption.Arc: return (s_arc, s_arcTooltip);
            case MillOption.Heat: return (s_heat, s_heatTooltip);
            case MillOption.Cooling: return (s_cooling, s_coolingTooltip);
            case MillOption.Crushing: return (s_crushing, s_crushingTooltip);
            case MillOption.Automation: return (s_automation, s_automationTooltip);
            case MillOption.Acid: return (s_acid, s_acidTooltip);
            case MillOption.Storage: return (s_storage, s_storageTooltip);
            default: throw new ArgumentOutOfRangeException(nameof(option));
        }
    }
    internal static readonly LocStr Stores = Loc.Str(P + "Stores", "Internal storage", "title of a panel in the window of the steel mill: how much of every product the mill holds");
    internal static readonly LocStr StoresTooltip = Loc.Str(P + "Stores__tooltip",
        "What the mill holds in its silo towers, tanks and the store of its product. The train station counts these stores as its own when it calls trains.", "explains the panel 'Internal storage'");
    internal static readonly LocStr Station = Loc.Str(P + "Station", "Train station", "title of a panel in the window of the steel mill");
    internal static readonly LocStr StationTooltip = Loc.Str(P + "Station__tooltip",
        "The station stands under the roof of the mill. All its modules are connected and set up at once; only rails to both ends of the hall are left to lay.", "explains the panel 'Train station'");
    internal static readonly LocStr Build = Loc.Str(P + "Build", "Build the station", "button: places a train station with all modules under the roof of the mill");
    internal static readonly LocStr BuildTooltip = Loc.Str(P + "Build__tooltip",
        "Places the station, 22 modules and the rails under the roof, with products and directions already set. Materials are delivered as for any other building.", "explains the button 'Build the station'");
    internal static readonly LocStr Remove = Loc.Str(P + "Remove", "Remove the station", "button: demolishes the train station under the roof of the mill");
    internal static readonly LocStr Unload = Loc.Str(P + "Unload", "Unloading", "label before the modules of a station that unload raw materials from trains; short");
    internal static readonly LocStr Load = Loc.Str(P + "Load", "Loading", "label before the modules of a station that load products into trains; short");
    internal static readonly LocStr ModuleTooltip = Loc.Str(P + "Module__tooltip",
        "Click to change the product this module brings. What the module holds is lost. A wagon stands at two modules.", "explains a button for one module of the station");
    internal static readonly LocStr None = Loc.Str(P + "None", "Not built", "state of the train station of a mill");
    internal static readonly LocStr NoResearch = Loc.Str(P + "NoResearch", "Train stations are not researched yet", "why the station of a mill cannot be built");
    internal static readonly LocStr2 Parts = Loc.Str2(P + "Parts", "Under construction: {0} / {1}", "how many parts of the station are finished, for example 12 / 23");
    internal static readonly LocStr Ready = Loc.Str(P + "Ready", "Ready", "state of the train station of a mill: all of it is built");
}

internal static class MillUi {
    internal static MillStations Stations;

    internal static void Apply(Harmony harmony) {
        Type inspector = Type.GetType("Mafi.Unity.Ui.Inspectors.MachineInspector, Mafi.Unity", throwOnError: true);
        harmony.Patch(AccessTools.GetDeclaredConstructors(inspector)[0], postfix: new HarmonyMethod(typeof(MillUi), nameof(AddPanels)));
        try {
            HideKinds(harmony);
        } catch (Exception e) {                                  // only convenience
            Log.Exception(e, "IntegratedWorks: every kind of mill will be seen in the lists of recipes");
        }
    }

    /// <summary>The game lists the recipes of all buildings in the recipe book, in the statistics and in a filter of blueprints: there is one steel mill and one copper mill in them, not hundreds.</summary>
    private static void HideKinds(Harmony harmony) {
        Type type(string name) => Type.GetType("Mafi.Unity." + name + ", Mafi.Unity", throwOnError: true);
        harmony.Patch(AccessTools.DeclaredMethod(type("Ui.CodexWindow"), "addUiRecipes") ?? throw new MissingMethodException("CodexWindow.addUiRecipes"),
            prefix: new HarmonyMethod(typeof(MillUi), nameof(IsSeen)));
        harmony.Patch(AccessTools.GetDeclaredConstructors(type("Ui.Statistics.ProductRecipeBreakdownView"), false)[0], postfix: new HarmonyMethod(typeof(MillUi), nameof(CleanStatistics)));
        harmony.Patch(AccessTools.GetDeclaredConstructors(type("Ui.Blueprints.BlueprintProtoFilterSection+SelectProtosDialog"), false)[0], postfix: new HarmonyMethod(typeof(MillUi), nameof(CleanFilter)));
    }

    private static bool IsSeen(Proto proto) => !MillKinds.IsHidden(proto);

    private static void CleanStatistics(object ___m_recipesByProduct) {
        MethodInfo clean = null;
        foreach (object entry in (IEnumerable)___m_recipesByProduct) {           // product -> (recipes that make it, recipes that take it)
            object lists = entry.GetType().GetProperty("Value").GetValue(entry);
            foreach (string name in new[] { "Item1", "Item2" }) {
                object list = lists.GetType().GetField(name).GetValue(lists);
                if (clean == null) clean = AccessTools.DeclaredMethod(typeof(MillUi), nameof(CleanEntries)).MakeGenericMethod(list.GetType().GetGenericArguments());
                clean.Invoke(null, new[] { list });
            }
        }
    }

    private static void CleanEntries<T>(Lyst<T> entries) {                       // T is private in the game
        FieldInfo machine = typeof(T).GetField("Machine") ?? throw new MissingFieldException("RecipeEntry.Machine");
        entries.RemoveWhere(entry => MillKinds.IsHidden((IProto)machine.GetValue(entry)));
    }

    private static void CleanFilter(object __instance, Lyst<IProtoWithIcon> ___m_entries) {
        if (___m_entries.RemoveWhere(proto => MillKinds.IsHidden(proto)) > 0) AccessTools.DeclaredMethod(__instance.GetType(), "refreshList").Invoke(__instance, new object[] { "" });
    }

    /// <summary>The window of every machine is one and the same: the panel is only seen for the mill.</summary>
    private static void AddPanels(BaseInspector<Machine> __instance) {
        try {
            AddOptions(__instance);
        } catch (Exception e) {                                  // the window is the one of every machine, it must not break for all of them
            Log.Exception(e, "IntegratedWorks: no switches for the systems of the mill");
        }
        AddStores(__instance);
        AddStation(__instance);
    }

    /// <summary>
    /// Every switch is the vanilla upgrade to another kind of mill, only its button is here, as the one for automatic control in the
    /// window of the nuclear reactor. All switches work on what the mill is going to be: while one system is being built the next
    /// click has both built, and a click back calls the works off. The arrow of the game in the header is hidden for the mill.
    /// </summary>
    private static void AddOptions(BaseInspector<Machine> window) {
        Machine mill() => MillStations.IsMill(window.Entity) ? window.Entity : null;
        MillKind now() => mill() is Machine own && MillKinds.TryGet(own.Prototype, out MillKind kind) ? kind : default;
        MillOption goal() => mill() is Machine own && own.ConstructionState is ConstructionState.PreparingUpgrade or ConstructionState.BeingUpgraded
            && window.Context.UpgradesManager.TryGetPendingUpgrade(mill(), out OngoingReplacementData works) && MillKinds.TryGet(works.NewProto, out MillKind kind) ? kind.Options : now().Options;

        var columns = new[] { new Column(2.pt()), new Column(2.pt()), new Column(2.pt()) };      // two would not leave room for the last system on a screen 1080 high
        for (int i = 0; i < MillKinds.Options.Length; i++) {
            MillOption option = MillKinds.Options[i];
            LocStr name = MillStrings.Of(option, false).name;
            MachineProto turned() => mill() == null ? null : MillKinds.With(now(), MillKinds.Turn(goal(), option));
            bool needsCleaning() => option == MillOption.Electrodes && (goal() & MillOption.Cleaning) == 0;
            ResearchNodeProto missing() => turned() is MachineProto to && MillKinds.TryGet(to, out MillKind kind) ? MillResearch.Missing(kind.Options) : null;
            bool isClosed() => needsCleaning() || missing() != null;

            var state = new Label();
            ButtonIcon button = new ButtonIcon(Button.ToggleGroup, MillData.IconOf(option)).Medium().Toggleable();
            button.ObserveSelected(() => (goal() & option) != 0);
            button.OnClick(() => {
                if (!isClosed() && turned() is MachineProto to) window.ScheduleCommand(new ReplaceEntityCmd(mill(), to));
            }, allowKeyPresses: false);
            Label about = new Label().TextOverflow(TextOverflow.Wrap).MaxWidth(360.px());
            Label research = new Label().TextOverflow(TextOverflow.Wrap).MaxWidth(360.px()).Color(Theme.WarningColor);
            var cost = new ReplaceCostRow(window.Context.AssetsManager);
            button.FloaterInteractive(new Column(2.pt()) { new Title(name).AlignSelfStretch(), about, research, cost }.AlignItemsStretch());
            window.Observe(() => now().IsCopper).Do(copper => about.Value(MillStrings.Of(option, copper).about.AsFormatted));
            window.Observe(turned).Observe(() => mill()?.Prototype).Observe(() => mill()?.ConstructionState).Do((to, from, _) => {
                bool costs = to != null && from != null && to != from;           // the way back costs nothing
                cost.Visible(costs);
                if (costs && mill() is Machine own) cost.Value(window.Context.UpgradesManager.GetCostToReplaceForUi(own, to, isMove: false));
            });
            window.Observe(isClosed).Do(closed => button.Enabled(!closed));
            window.Observe(missing).Do(node => {
                research.Visible(node != null);
                if (node != null) research.Value(MillStrings.ResearchFor.Format(node.Strings.Name.AsFormatted));
            });
            window.Observe(() => now().Has(option)).Observe(() => (goal() & option) != 0).Observe(needsCleaning).Observe(() => MillResearch.Missing(option) != null).Do((there, wanted, dirty, unknown) => {
                state.Value((there ? wanted ? MillStrings.On : MillStrings.Going : wanted ? MillStrings.Coming : unknown ? MillStrings.NeedsResearch : dirty ? MillStrings.NeedsCleaning : MillStrings.Off).AsFormatted);
                state.Color(there != wanted ? Theme.WarningColor : there ? Theme.PositiveColor : Theme.InactiveColor);
            });
            var row = new Row(2.pt()) { new ToggleButtonGroupRow { button }, new Column { new Label(name).FontBold(), state }.AlignItemsStart() }.AlignItemsCenter();
            window.Observe(() => turned() != null).Do(there => row.Visible(there));      // a steel mill makes no acid
            columns[i * columns.Length / MillKinds.Options.Length].Add(row);
        }
        PanelWithHeader panel = window.AddPanelWithHeader(new Row(2.pt()) { columns[0].AlignItemsStretch(), columns[1].AlignItemsStretch(), columns[2].AlignItemsStretch() }.AlignItemsStart().JustifyItemsSpaceBetween());
        panel.Header.Add(new Label(MillStrings.Systems).Tooltip(MillStrings.SystemsTooltip.AsFormatted).FontBold());
        window.Observe(() => mill() != null).Do(own => panel.Visible(own));

        // the game shows and hides the arrow itself, so it goes into a row of its own, which is hidden for the mill
        if (!(window.TopRightButtons.AllChildren.FirstOrDefault() is ButtonIcon arrow)) return;
        arrow.RemoveFromHierarchy();
        var holder = new Row { arrow };
        window.TopRightButtons.InsertAt(0, holder);
        window.Observe(() => mill() != null).Do(own => holder.Visible(!own));
    }

    /// <summary>A bar for every product: raw materials on the left, what the mill makes on the right.</summary>
    private static void AddStores(BaseInspector<Machine> window) {
        Machine mill() => MillStations.IsMill(window.Entity) ? window.Entity : null;
        Column bars(ProductProto[] products, bool input) {
            var column = new Column(2.pt());
            foreach (ProductProto product in products) {
                var bar = new ProductBufferUi();
                window.Observe(() => mill() is Machine own ? input ? own.GetInputQuantityFor(product) : own.GetOutputQuantityFor(product) : Quantity.Zero)
                    .Observe(() => mill() is Machine own ? input ? own.GetInputCapacityFor(product) : own.GetOutputCapacityFor(product) : Quantity.Zero)
                    .Do((stored, capacity) => {
                        bar.Values(product.SomeOption(), stored, capacity);
                        bar.Visible(capacity.IsPositive);        // not every mill has all of them
                    });
                column.Add(bar);
            }
            return column.AlignItemsStretch().FlexGrow(1f, 50.Percent());
        }
        PanelWithHeader panel = window.AddPanelWithHeader(new Row(4.pt()) { bars(Stations.Needs, true), bars(Stations.Makes, false) }.AlignItemsStart());
        panel.Header.Add(new Label(MillStrings.Stores).Tooltip(MillStrings.StoresTooltip.AsFormatted).FontBold());
        window.Observe(() => mill() != null).Do(own => panel.Visible(own));
    }

    private static void AddStation(BaseInspector<Machine> window) {
        Machine mill() => MillStations.IsMill(window.Entity) ? window.Entity : null;
        void send(MillAction action, int module = 0, int product = 0) {
            if (mill() is Machine own) window.ScheduleCommand(new MillStationCmd(own.Id, action, module, product));
        }
        TrainStationModule moduleAt(int i) => mill() is Machine own ? Stations.ModuleAt(own, i) : null;

        var state = new StatusDisplay();
        var build = new ButtonText(Button.Primary, MillStrings.Build.AsFormatted, () => send(MillAction.Build));
        build.Tooltip(MillStrings.BuildTooltip.AsFormatted);
        var remove = new ButtonText(Button.Danger, MillStrings.Remove.AsFormatted, () => send(MillAction.Remove));
        var head = new Row(4.pt()) { state.FlexGrow(1f), build, remove };

        var raw = new Row(1.pt()) { new Label(MillStrings.Unload).Width(80.px()) };
        var made = new Row(1.pt()) { new Label(MillStrings.Load).Width(80.px()) };
        MillKind kindNow() => mill() is Machine own && MillKinds.TryGet(own.Prototype, out MillKind kind) ? kind : default;
        for (int i = 0; i < MillData.Modules; i++) {
            int module = i;
            ProductProto usual() => Stations.Products[MillStations.UsualProduct(kindNow(), module)];
            void show(Icon icon) => window.Observe(() => moduleAt(module)?.StoredProduct.ValueOrNull).Observe(usual).Do((product, wanted) => {
                icon.Value(((IProtoWithIcon)(product ?? wanted)).SomeOption());
                icon.Opacity(product == null ? 0.35f : 1f);
            });
            bool isRaw(bool copper) => MillStations.IsRaw(new MillKind(MillOption.None, copper), module);
            if (isRaw(false) || isRaw(true)) {
                var button = new ButtonIcon(Button.General, usual(), () => {
                    if (mill() != null) send(MillAction.SetProduct, module, Stations.NextRaw(kindNow(), module, moduleAt(module)?.StoredProduct.ValueOrNull));
                });
                button.Tooltip(MillStrings.ModuleTooltip.AsFormatted);
                raw.Add(button);
                show(button.Icon);
                window.Observe(() => MillStations.IsRaw(kindNow(), module)).Do(own => button.Visible(own));
                window.Observe(() => moduleAt(module) is TrainStationModule there && MillStations.Choices(kindNow(), module).Length > 1 && there.IsConstructed).Do(can => button.Enabled(can));        // nothing else comes to a module for electrodes
            }
            if (!isRaw(false) || !isRaw(true)) {                 // a copper mill has one module of raw materials more and one of slag less
                Icon icon = new Icon(usual()).Medium();
                made.Add(icon);
                show(icon);
                window.Observe(() => !MillStations.IsRaw(kindNow(), module)).Do(own => icon.Visible(own));
            }
        }

        PanelWithHeader panel = window.AddPanelWithHeader(head, raw.MarginTop(2.pt()), made.MarginTop(1.pt()));
        panel.Header.Add(new Label(MillStrings.Station).Tooltip(MillStrings.StationTooltip.AsFormatted).FontBold());
        window.Observe(() => mill() != null).Do(own => panel.Visible(own));
        window.Observe(() => count(mill(), ready: false)).Observe(() => count(mill(), ready: true)).Observe(() => mill() != null && Stations.IsUnlocked(kindNow()))
            .Observe(() => mill() is Machine own ? Stations.ProblemOf(own) : null).Do((placed, ready, unlocked, problem) => {
                build.Visible(placed < MillStations.Pieces || problem != null).Enabled(unlocked);
                remove.Visible(placed > 0);
                if (problem != null) state.As(problem.AsLoc(), DisplayState.Danger);
                else if (!unlocked) state.As(MillStrings.NoResearch, DisplayState.Warning);
                else if (placed == 0) state.As(MillStrings.None, DisplayState.Inactive);
                else if (ready < MillStations.Pieces) state.As(MillStrings.Parts.Format(ready.ToString(), MillStations.Pieces.ToString()), DisplayState.Important);
                else state.As(MillStrings.Ready, DisplayState.Positive);
            });
    }

    private static int count(Machine mill, bool ready) {
        if (mill == null) return 0;
        Stations.Count(mill, out int placed, out int built);
        return ready ? built : placed;
    }
}
