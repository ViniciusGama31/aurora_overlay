using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static Refarmed.Tools.Cheats.IntegratedWindow;
using CheatEffect = Refarmed.Tools.Cheats.Effect;

namespace Refarmed.Tools.Cheats;

// As abas possuem controles temporários. Os rascunhos e a seleção dos aldeões sobrevivem à navegação.
internal sealed partial class Companion
{
    private TextBlock? pageSummary, exactSummary, fieldSummary;
    private UniformGrid? homeStats;
    private readonly List<TextBlock> homeValues = new();
    private CropGrid? integratedCropGrid;
    private UniformGrid? integratedMineGrid;
    private Button? exactControl;
    private TextBlock? mineLegend;
    private ListBox? fieldChoices;
    private Button? undoWeather;
    private GameSession.Forecast? shownForecast;
    private readonly List<Villager> trackedVillagers = new();
    private bool villagerHudVisible = true;
    private Action? refreshVillagerPicker;
    private Field? integratedField;
    private PanelEntry? integratedEntry;
    private string integratedCheatQuery = "";
    private string? integratedCheatCategory;
    private uint editValue;
    // Bridge indica se o botão também depende da confirmação pela camada Vulkan.
    private readonly List<(Button Control, bool Bridge)> integratedWriteButtons = new();

    /// <summary>
    /// Registra o requisito do comando. O botão nasce bloqueado até a primeira leitura válida da sessão.
    /// </summary>
    private Button WriteButton(string label, Action action, bool bridge = true)
    {
        // A identidade do comando é a do início do clique. Um estado carregado antes da
        // soltura do mouse não pode receber a intenção da partida anterior.
        (GameSession Game, long Restore)? pressed = null;
        var control = Button(label, () => RunIntegrated(() =>
        {
            var requested = pressed;
            pressed = null;
            if (game is not { Alive: true } current || !quickReadable ||
                (requested != null && requested.Value.Game != current))
                throw new InvalidOperationException("A sessão mudou. Confira a partida antes de aplicar.");
            current.RequireCurrent(requested?.Restore ?? current.JourneyRestores);
            action();
        }));
        control.PreviewMouseLeftButtonDown += (_, _) =>
            pressed = game is { } current ? (current, current.JourneyRestores) : null;
        control.IsEnabled = false;
        control.FontWeight = FontWeights.Bold;
        control.Tag = true;
        integratedWriteButtons.Add((control, bridge));
        return control;
    }

    /// <summary>
    /// Encaminha a escolha de uma aba para sua tela, distinguindo a recomendação da Jornada da lista de
    /// tarefas.
    /// </summary>
    private void OpenIntegratedTab(string tab)
    {
        ManualNavigation();
        if (integrated is null)
            return;
        if (IsQuickTab(tab)) { OpenQuick(tab); return; }
        if (tab.StartsWith("cheat:", StringComparison.Ordinal)) { OpenDestination(tab); return; }
        if (OpenVisualDestination(tab)) return;
        if (tab is "Jornada" or "Recomendação" or "Voltar à Jornada")
        {
            OpenJourney(tab);
            return;
        }
        integratedTab = tab;
        var body = PrepareIntegratedPage(tab);
        switch (tab)
        {
            case "Cheats": ShowIntegratedCheats(body); break;
            case "Guia": ShowIntegratedGuide(body, GuideSection.Strategies); break;
            case "Presentes": ShowIntegratedGuide(body, GuideSection.People); break;
            case "Aldeões": ShowIntegratedVillagers(body); break;
            case "Fazenda": ShowIntegratedFarm(body); break;
            case "Mineração": ShowIntegratedMining(body); break;
            case "Ajustes": ShowIntegratedSettings(body); break;
            case "Mais": ShowMore(body); break;
            case EditorTab: ShowAppearanceEditor(body); break;
            default: ShowIntegratedHome(body); break;
        }
        nextIntegratedRefresh = 0;
        RunIntegrated(RefreshIntegratedData);
    }

    /// <summary>
    /// Descarta referências da página anterior para impedir que o ciclo periódico escreva em controles
    /// antigos.
    /// </summary>
    private StackPanel PrepareIntegratedPage(string title, string? cheat = null)
    {
        if (integratedTab != "Jornada" || journeyView is not ("Hoje" or "Rotina")) dailyRows.Clear();
        VisitPage(title, cheat);
        shortcutPicker = null;
        dashboardManualSearch = false;
        integrated!.SetPage(title, integratedTab);
        homeStats = null;
        homeValues.Clear();
        homeActions.Clear();
        pageSummary = exactSummary = fieldSummary = null;
        refreshVillagerPicker = null;
        integratedCropGrid = null;
        integratedMineGrid = null;
        exactControl = null;
        mineLegend = null;
        fieldChoices = null;
        integratedField = null;
        undoWeather = null;
        shownForecast = null;
        integratedEntry = null;
        integratedWriteButtons.Clear();
        return integrated.ContentPanel;
    }

    /// <summary>Reúne o resumo da partida, os favoritos e as ações de acesso rápido na mesma página.</summary>
    private void ShowIntegratedHome(StackPanel body)
    {
        pageSummary = Label("Aguardando a partida…", 15);
        var stats = new Dictionary<string, UIElement>();
        homeStats = new UniformGrid { Columns = 2, Visibility = Visibility.Collapsed };
        // A ordem dos ícones acompanha os quatro índices de homeValues em ReadIntegratedData.
        foreach (var (name,icon) in new[] { ("Horário","clock"), ("Dinheiro","coin"), ("Energia","heart"), ("Fadiga","watering_can") })
        {
            var stat = new DockPanel();
            stat.Children.Add(Artwork("icons/gameplay/" + icon + "_64.png", 25));
            var value = Label("", 15);
            value.VerticalAlignment = VerticalAlignment.Center;
            stat.Children.Add(value);
            homeValues.Add(value);
            stats[name] = new AuroraCard { Child = stat, Margin = new Thickness(3), Padding = new Thickness(6, 1, 2, 1),
                Background = new SolidColorBrush(Color.FromRgb(51, 35, 24)), CornerRadius = new CornerRadius(7) };
        }
        foreach (string id in Layout.Visible(VisualLayout.Stats)) homeStats.Children.Add(stats[id]);
        var favorites = new StackPanel();
        favorites.Children.Add(Label("Favoritos", 20));
        var entries = preferences.Load().Select(id => PanelCatalog.Entries.FirstOrDefault(e => e.Id == id))
            .OfType<PanelEntry>().ToArray();
        if (entries.Length == 0)
            favorites.Children.Add(Label("Adicione cheats aos favoritos pelo catálogo."));
        HomeGroup(favorites, entries);
        // Exclua dos atalhos padrão os comandos que o jogador já destacou como favoritos.
        var quick = PanelCatalog.QuickAccess.Except(entries).ToArray();
        var quickPanel = new StackPanel();
        if (quick.Length > 0)
            quickPanel.Children.Add(Label("Acesso rápido", 20));
        HomeGroup(quickPanel, quick);
        ArrangeBlocks(body, VisualLayout.Home, new()
        {
            ["Data"] = pageSummary, ["Indicadores"] = homeStats, ["Favoritos"] = favorites,
            ["Acesso rápido"] = quickPanel, ["Catálogo"] = Button("Ver catálogo completo", () => OpenIntegratedTab("Cheats"))
        });
    }

    /// <summary>
    /// Combina categoria, texto e fixação de forma cumulativa e conserva a posição de retorno ao catálogo.
    /// </summary>
    private void ShowIntegratedCheats(StackPanel body)
    {
        var saved = preferences.Load().ToHashSet();
        var results = List(Array.Empty<object>(), item =>
        {
            var entry = ((CatalogRow)item).Entry;
            lastCatalogId = entry.Id;
            OpenIntegratedCheat(entry, "Cheats");
        }, 360);
        navigationList = results;
        results.ItemTemplate = ResultTemplate();
        results.SizeChanged += (_,_) => results.MaxHeight = results.ActualWidth >= 690 ? 452 : 256;
        var pinned = Button("", () => { });
        pinned.ToolTip = "Mostrar somente os favoritos";
        AutomationProperties.SetName(results, "Resultados de cheats");
        var count = Label("");
        void Refresh()
        {
            var rows = PanelCatalog.Search(integratedCheatQuery, integratedCheatCategory)
                .Where(entry => !pinnedOnly || saved.Contains(entry.Id))
                .Select(entry => new CatalogRow(entry,saved.Contains(entry.Id))).ToArray();
            results.ItemsSource = rows;
            pinned.Tag = pinnedOnly;
            pinned.Content = pinnedOnly ? "✓ Favoritos" : "★ Favoritos";
            count.Text = rows.Length == 0 ? "Sem resultados. Limpe os filtros ou altere a busca." :
                $"{rows.Length} {(rows.Length == 1 ? "resultado" : "resultados")} · clique para editar";
            results.Visibility = rows.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            // Role até a ficha sem selecioná-la. Alterar SelectedItem abriria novamente o editor.
            if (rows.Length > 0)
                results.ScrollIntoView(rows.FirstOrDefault(r => r.Entry.Id == lastCatalogId) ?? rows[0]);
        }
        const string all = "Todas as categorias";
        var categoryPanel = new StackPanel { Visibility = Visibility.Collapsed };
        StackPanel? keyboard = null;
        string FilterCaption() => $"{integratedCheatCategory ?? all} ▾";
        var filter = Button(FilterCaption(), () =>
        {
            bool open = categoryPanel.Visibility != Visibility.Visible;
            // Limpe a seleção ao reabrir para que escolher a mesma categoria também dispare o evento.
            if (open)
                ((ListBox)categoryPanel.Children[0]).SelectedIndex = -1;
            if (open && keyboard is not null)
                keyboard.Visibility = Visibility.Collapsed;
            categoryPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        });
        filter.ToolTip = "Filtrar cheats por categoria";
        var categories = PanelCatalog.Entries.Select(entry => entry.Category).Distinct().OrderBy(category => category, StringComparer.CurrentCulture).Prepend(all);
        var categoryList = List(categories.Cast<object>(), item =>
        {
            integratedCheatCategory = (string)item == all ? null : (string)item;
            filter.Content = FilterCaption();
            categoryPanel.Visibility = Visibility.Collapsed;
            Refresh();
        }, 190);
        AutomationProperties.SetName(categoryList, "Categorias de cheats");
        categoryPanel.Children.Add(categoryList);
        var filterBar = new DockPanel();
        var clearFilter = Button("Limpar", () =>
        {
            integratedCheatCategory = null;
            integratedCheatQuery = "";
            pinnedOnly = false;
            lastCatalogId = null;
            OpenIntegratedTab("Cheats");
        });
        clearFilter.ToolTip = "Limpar categoria e texto de busca";
        DockPanel.SetDock(clearFilter, Dock.Right);
        pinned.Click += (_,_) => { pinnedOnly = !pinnedOnly; Refresh(); };
        DockPanel.SetDock(pinned, Dock.Right);
        filterBar.Children.Add(clearFilter);
        filterBar.Children.Add(pinned);
        filterBar.Children.Add(filter);
        var filters = new StackPanel();
        filters.Children.Add(filterBar);
        filters.Children.Add(categoryPanel);
        var search = new StackPanel();
        keyboard = AddVirtualKeyboard(search, value =>
        {
            integratedCheatQuery = value;
            Refresh();
        }, integratedCheatQuery, () => categoryPanel.Visibility = Visibility.Collapsed);
        ArrangeBlocks(body, VisualLayout.Cheats, new()
        {
            ["Filtros"] = filters, ["Busca"] = search, ["Quantidade"] = count, ["Resultados"] = results
        });
        Refresh();
    }

    /// <summary>
    /// Abre a mesma ficha a partir de um favorito, da Jornada ou dos resultados, com retorno à origem.
    /// </summary>
    private void OpenIntegratedCheat(PanelEntry entry, string returnTab)
    {
        if (integrated is null)
            return;
        ManualNavigation();
        integratedTab = "Cheats";
        var body = PrepareIntegratedPage(entry.Name, entry.Id);
        var actions = new UniformGrid { Columns = 2 };
        actions.Children.Add(Button("‹ Voltar", () =>
        {
            if (navigation.CanGoBack) OpenQuick("Voltar");
            else OpenIntegratedTab(returnTab == "Jornada" ? "Voltar à Jornada" : returnTab);
        }));
        actions.Children.Add(FavoriteButton(entry));
        body.Children.Add(actions);
        RenderCheatEditor(body, entry);
        AddBindingEditor(body, "open:" + entry.Id, 0, () => 0, openOnly: true);
        nextIntegratedRefresh = 0;
        RunIntegrated(RefreshIntegratedData);
    }

    /// <summary>
    /// Atualiza a preferência persistida e invalida a lista de botões do dashboard após uma mudança.
    /// </summary>
    private Button FavoriteButton(PanelEntry entry)
    {
        string FavoriteText() => preferences.Load().Contains(entry.Id) ? "Remover dos favoritos" : "★ Favoritar";
        var favorite = Button(FavoriteText(), () => { });
        favorite.Click += (_, _) => RunIntegrated(() =>
        {
            var saved = preferences.Load().ToList();
            if (!saved.Remove(entry.Id))
                saved.Add(entry.Id);
            preferences.Save(saved);
            dashboardEntries = null;
            nextIntegratedRefresh = 0;
            favorite.Content = FavoriteText();
            integrated?.SetStatus(saved.Contains(entry.Id) ? "Cheat adicionado ao Início." : "Cheat removido dos favoritos.");
        });
        return favorite;
    }

    /// <summary>
    /// Constrói um editor de ação, efeito ou valor. Fichas agrupadas mantêm a última posição escolhida.
    /// </summary>
    private void RenderCheatEditor(StackPanel editor, PanelEntry entry)
    {
        integratedEntry = entry;
        integratedField = null;
        integratedWriteButtons.Clear();
        fieldSummary = Label("Selecione um valor.");
        editor.Children.Add(fieldSummary);
        if (entry == PanelCatalog.OutdoorWater)
        {
            editor.Children.Add(WriteButton("Regar canteiros secos", () => RunIntegrated(() => ExecuteIntegrated(entry, null, 0))));
            AddBindingEditor(editor, entry.Id, 0, () => 0);
            return;
        }
        if (entry.Effect != CheatEffect.None)
        {
            editor.Children.Add(EffectButton(entry));
            AddEffectSettings(editor, entry.Effect);
            AddBindingEditor(editor, entry.Id, 0, () => 0);
            return;
        }
        var fieldEditor = new StackPanel();
        if (entry.Fields.Count > 1)
        {
            var fields = List(entry.Fields.Cast<object>(), selected =>
            {
                fieldEditor.Children.Clear();
                RenderField(fieldEditor, entry, (Field)selected);
                RunIntegrated(RefreshIntegratedData);
            }, 110);
            editor.Children.Add(fields);
            // A seleção inicial também chama RenderField. Centralize ali a montagem do subeditor.
            fields.SelectedIndex = Math.Max(0, Array.FindIndex(entry.Fields.ToArray(), f => f.Address == selectedFields.GetValueOrDefault(entry.Id)));
        }
        else
            RenderField(fieldEditor, entry, entry.Fields[0]);
        editor.Children.Add(fieldEditor);
    }

    /// <summary>
    /// Separa o valor proposto do valor lido e identifica cada rascunho pelo par ficha e endereço.
    /// </summary>
    private void RenderField(StackPanel editor, PanelEntry entry, Field field)
    {
        integratedField = field;
        fieldChoices = null;
        integratedWriteButtons.Clear();
        if (entry.Fields.Count > 1 || entry.Name != field.Name)
            editor.Children.Add(Label(field.Name));
        var existing = liveBindings.FirstOrDefault(x => x.Entry == entry.Id && x.Address == field.Address);
        selectedFields[entry.Id] = field.Address;
        var key = (entry.Id, field.Address);
        void Draft(uint value) => fieldDrafts[key] = editValue = value;
        // Priorize a edição atual, depois o valor salvo no atalho e por último o padrão da ficha.
        editValue = fieldDrafts.GetValueOrDefault(key, existing?.Value ?? field.Maximum);
        if (field.Address==Catalog.Weather)
        {
            // A previsão depende do dia em curso. Comece sem escolha válida até a leitura da partida,
            // evitando reaplicar o clima editado em outro dia.
            editValue=uint.MaxValue;
            RunIntegrated(()=>
            {
                if (IntegratedGameSession() is { } target && target.OverlayPlayable())
                {
                    shownForecast=target.ForecastNow();
                    editValue=shownForecast.Value.Tomorrow;
                }
            });
            editor.Children.Add(Label("Vale só para amanhã. Depois, o jogo volta a sortear. Algumas datas exigem sol.",13));
        }
        if (field.Rule == LiveRule.Clock)
        {
            // Um valor além do último minuto do dia não é uma hora válida. Sem leitura, comece às 6h.
            if ((!fieldDrafts.ContainsKey(key) && existing is null) || editValue >= 1440)
                editValue = CurrentClock() ?? 360;
            AddClockPicker(editor, editValue, Draft);
            editor.Children.Add(WriteButton("Aplicar horário", () => RunIntegrated(() => ExecuteIntegrated(entry, field, editValue))));
            AddBindingEditor(editor, entry.Id, field.Address, () => editValue);
            return;
        }
        if (field.Rule == LiveRule.Mine)
        {
            AddMineSettings(editor);
            editor.Children.Add(WriteButton("Ligar minérios nesta visita", () => RunIntegrated(() => ExecuteIntegrated(entry, field, 1))));
            editor.Children.Add(WriteButton("Restaurar distribuição original", () => RunIntegrated(() => ExecuteIntegrated(entry, field, 0))));
            AddBindingEditor(editor, entry.Id, field.Address, () => 1);
            return;
        }
        if (field.Choices is { } choices)
        {
            var current = Label("");
            var choiceList = List(choices.Cast<object>(), item =>
            {
                var choice = (Choice)item;
                if (field.Address == Catalog.Weather) editValue = choice.Value;
                else Draft(choice.Value);
                current.Text = $"Valor escolhido · {choice.Label}";
            }, 140);
            int index = Array.FindIndex(choices.ToArray(), c => c.Value == editValue);
            fieldChoices = choiceList;
            choiceList.SelectedIndex = index >= 0 ? index : field.Address==Catalog.Weather ? -1 : 0;
            choiceList.SelectionChanged += (_, _) =>
            {
                if (choiceList.SelectedItem is Choice)
                    RunIntegrated(RefreshIntegratedData);
            };
            if (choices.Count > 12)
            {
                // A busca muda apenas a lista visível. A edição precisa continuar associada a uma opção
                // presente nela.
                AddVirtualKeyboard(editor, query =>
                {
                    var matches = choices.Where(c => Matches(c.Label, query)).ToArray();
                    choiceList.ItemsSource = matches;
                    choiceList.SelectedItem = matches.FirstOrDefault(c => c.Value == editValue);
                    current.Text = matches.Length == 0 ? "Nenhum resultado. Limpe a busca." :
                        choiceList.SelectedItem is Choice selected ? $"Selecionado · {selected.Label}" : "Escolha um resultado.";
                    RunIntegrated(RefreshIntegratedData);
                });
            }
            editor.Children.Add(current);
            editor.Children.Add(choiceList);
        }
        else if (field.Minimum != field.Maximum)
        {
            var current = Label($"Entre {field.Minimum:N0} e {field.Maximum:N0}");
            editor.Children.Add(current);
            AddNumberPad(editor, editValue, field.Maximum, Draft);
        }
        editor.Children.Add(WriteButton("Aplicar agora", () => RunIntegrated(() => ExecuteIntegrated(entry, field, editValue))));
        if(field.Address==Catalog.Weather)
        {
            undoWeather=WriteButton("Desfazer previsão",()=>RunIntegrated(()=>
                SendForecast(IntegratedGameSession() ?? throw new InvalidOperationException("Sessão encerrada."),field,0,true)));
            undoWeather.ToolTip="Restaura a previsão anterior somente neste dia e nesta sessão, antes de recarregar.";
            editor.Children.Add(undoWeather);
        }
        AddBindingEditor(editor, entry.Id, field.Address, () => editValue);
    }

    /// <summary>
    /// Persiste os parâmetros de repetição separadamente do estado ligado ou desligado do efeito.
    /// </summary>
    private void AddEffectSettings(StackPanel editor, CheatEffect effect)
    {
        var settings = preferences.LoadEffects();
        void Change(EffectSettings updated)
        {
            if (!updated.Valid)
                return;
            preferences.SaveEffects(updated);
            if (game is { Alive: true })
                game.Settings = updated;
        }
        if (effect == CheatEffect.Materials)
            AddNumberPad(editor, settings.Materials, 999, amount => { settings = settings with { Materials = amount }; Change(settings); });
        else if (effect == CheatEffect.Water)
            AddNumberPad(editor, settings.Water, 100, capacity => { settings = settings with { Water = capacity }; Change(settings); });
        else if (effect == CheatEffect.Clock)
        {
            var mode = Label(settings.ClockMinute is null ? "Congelar no horário atual" : "Horário escolhido");
            editor.Children.Add(mode);
            AddClockPicker(editor, settings.ClockMinute ?? CurrentClock() ?? 360, minute =>
            {
                settings = settings with { ClockMinute = minute };
                mode.Text = "Horário escolhido";
                Change(settings);
            });
            editor.Children.Add(Button("Congelar no horário atual", () =>
            {
                // Nulo instrui o efeito a manter o horário encontrado na partida. Zero significa meia-noite.
                settings = settings with { ClockMinute = null };
                mode.Text = "Congelar no horário atual";
                Change(settings);
            }));
        }
        else if (effect == CheatEffect.Weather)
        {
            var modes = new Dictionary<Storms, Button>();
            foreach (var storm in new[] { Storms.Hurricane, Storms.Blizzard, Storms.Both })
            {
                var option = Button(storm == Storms.Both ? "Ambas" : storm == Storms.Hurricane ? "Furacão" : "Nevasca",
                    () => RunIntegrated(() =>
                    {
                        settings = settings with { Storms = storm };
                        Change(settings);
                        foreach (var (kind, control) in modes)
                            control.Tag = kind == storm;
                    }));
                option.Tag = settings.Storms == storm;
                modes.Add(storm, option);
                editor.Children.Add(option);
            }
        }
    }

    /// <summary>Configura as opções da mina de inverno para a próxima aplicação manual.</summary>
    private void AddMineSettings(StackPanel body)
    {
        var mine = preferences.LoadMine();
        var label = Label("");
        var ores = new Dictionary<MineOre, Button>();
        void Refresh()
        {
            label.Text = $"Andares {mine.First} a {mine.Last} · escolha pelo menos um minério";
            foreach (var (ore, button) in ores)
                button.Tag = mine.Ores.HasFlag(ore);
        }
        void Save(MineSettings next)
        {
            if (!next.Valid)
            {
                integrated?.SetStatus("Mantenha pelo menos um minério selecionado.");
                return;
            }
            integrated?.SetStatus("");
            mine = next;
            preferences.SaveMine(next);
            Refresh();
        }
        body.Children.Add(label);
        foreach (var (name, ore) in new[] { ("Mystrile", MineOre.Mystrile), ("Oricalco", MineOre.Orichalcum), ("Adamantita", MineOre.Adamantite) })
        {
            ores[ore] = Button(name, () => RunIntegrated(() => Save(mine with { Ores = mine.Ores ^ ore })));
            body.Children.Add(ores[ore]);
        }
        // As duas pontas do intervalo são inclusivas. O ajuste de uma delas nunca atravessa a outra.
        body.Children.Add(Button("Primeiro andar +", () => RunIntegrated(() => Save(mine with { First = Math.Min(mine.Last, mine.First + 1) }))));
        body.Children.Add(Button("Primeiro andar −", () => RunIntegrated(() => Save(mine with { First = Math.Max(1, mine.First - 1) }))));
        body.Children.Add(Button("Último andar +", () => RunIntegrated(() => Save(mine with { Last = Math.Min(10, mine.Last + 1) }))));
        body.Children.Add(Button("Último andar −", () => RunIntegrated(() => Save(mine with { Last = Math.Max(mine.First, mine.Last - 1) }))));
        Refresh();
    }

    private StackPanel? shortcutPicker;

    /// <summary>
    /// Há um só teclado de atalhos visível. Criá-lo sob demanda evita montar centenas de botões
    /// ao abrir a central, e evita confundir a tecla de consulta com a de execução.
    /// </summary>
    private void AddShortcutChooser(StackPanel body, string caption, Action<Native.KeyChord?> save)
    {
        var picker = new StackPanel { Visibility = Visibility.Collapsed };
        Link(body, caption, () =>
        {
            bool reveal = picker.Visibility != Visibility.Visible;
            if (shortcutPicker != null) shortcutPicker.Visibility = Visibility.Collapsed;
            shortcutPicker = reveal ? picker : null;
            if (!reveal) return;
            picker.Visibility = Visibility.Visible;
            if (picker.Children.Count > 0) return;
            bool shift = false;
            var modifier = Link(picker, "Ctrl esquerdo", () => { });
            modifier.Click += (_, _) =>
            {
                shift = !shift;
                modifier.Content = shift ? "Ctrl esquerdo + Shift" : "Ctrl esquerdo";
            };
            void Apply(Native.KeyChord? chord) => RunIntegrated(() =>
            {
                save(chord);
                picker.Visibility = Visibility.Collapsed;
                shortcutPicker = null;
            });
            var grid = Row(picker, 6);
            foreach (char letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
                Link(grid, letter.ToString(), () => Apply(new Native.KeyChord(letter,
                    Native.ShortcutModifiers.LeftControl | (shift ? Native.ShortcutModifiers.Shift : Native.ShortcutModifiers.None))));
            Link(picker, "Remover atalho", () => Apply(null));
        });
        body.Children.Add(picker);
    }

    /// <summary>O vínculo de consulta tem identificador independente e não carrega um valor para aplicar.</summary>
    private void AddBindingEditor(StackPanel editor, string entry, int address, Func<uint> value, bool openOnly = false)
    {
        var existing = liveBindings.FirstOrDefault(x => x.Entry == entry && x.Address == address);
        string purpose = openOnly ? "Abrir ficha" : "Executar cheat";
        var display = Label(purpose + " · " + ShortcutSettingsWindow.Describe(existing?.Chord));
        editor.Children.Add(display);
        AddShortcutChooser(editor, "Configurar tecla · " + purpose, chord =>
        {
            if (chord != null && !openOnly && fieldChoices is { SelectedItem: null })
                throw new InvalidOperationException("Escolha um resultado antes de configurar o atalho.");
            SaveBinding(entry, address, chord == null || openOnly ? 0 : value(), chord);
            display.Text = purpose + " · " + ShortcutSettingsWindow.Describe(chord);
            integrated?.SetStatus(chord == null ? "Atalho removido." : openOnly ?
                "Tecla para abrir a ficha salva." : "Atalho e valor salvos.");
        });
    }

    /// <summary>Compara trechos de texto para filtrar opções de uma lista de edição.</summary>
    private static bool Matches(string text, string query) =>
        System.Globalization.CultureInfo.GetCultureInfo("pt-BR").CompareInfo.IndexOf(text, query.Trim(),
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;

    /// <summary>Permite buscar com o mouse sem exigir que o teclado físico perca o vínculo com o jogo.</summary>
    private static StackPanel AddVirtualKeyboard(StackPanel body, Action<string> changed, string initial = "", Action? opening = null)
    {
        string query = initial;
        var display = Label(initial, 15);
        display.Visibility = initial.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        var keys = new StackPanel { Visibility = Visibility.Collapsed };
        var letters = new UniformGrid { Columns = 9 };
        var commands = new UniformGrid { Columns = 3 };
        keys.Children.Add(letters);
        keys.Children.Add(commands);
        void Update(string value)
        {
            query = value;
            display.Text = value;
            display.Visibility = value.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            changed(value);
        }
        body.Children.Add(Button("Teclado de busca", () =>
        {
            bool open = keys.Visibility != Visibility.Visible;
            if (open)
                opening?.Invoke();
            keys.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        }));
        body.Children.Add(display);
        foreach (char character in "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789")
            letters.Children.Add(Button(character.ToString(), () => Update(query + character)));
        foreach (var (caption, action) in new (string, Func<string, string>)[] {
            ("Espaço", text => text + " "), ("⌫", text => text.Length == 0 ? text : text[..^1]), ("Limpar", _ => "") })
            commands.Children.Add(Button(caption, () => Update(action(query))));
        body.Children.Add(keys);
        return keys;
    }

    /// <summary>
    /// Substitui o rascunho no primeiro dígito e recusa entradas que ultrapassem o limite do campo.
    /// </summary>
    private static void AddNumberPad(StackPanel body, uint initial, uint maximum, Action<uint> changed)
    {
        string value = initial.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var display = Label(value, 20);
        body.Children.Add(display);
        bool replace = true;
        void Update(string next)
        {
            value = next;
            display.Text = value;
            if (uint.TryParse(value, out uint parsed))
                changed(parsed);
        }
        var keys = new UniformGrid { Columns = 4 };
        foreach (char digit in "1234567890")
            keys.Children.Add(Button(digit.ToString(), () =>
            {
                string next = replace || value == "0" ? digit.ToString() : value + digit;
                replace = false;
                if (uint.TryParse(next, out uint amount) && amount <= maximum)
                    Update(next);
                else
                    display.Text = $"{value}  ·  limite {maximum:N0}";
            }));
        keys.Children.Add(Button("⌫", () => { replace = false; Update(value.Length <= 1 ? "0" : value[..^1]); }));
        keys.Children.Add(Button("Limpar", () => { replace = false; Update("0"); }));
        body.Children.Add(keys);
    }

    /// <summary>
    /// Obtém o minuto atual para inicializar o seletor apenas quando a sessão oferece uma hora válida.
    /// </summary>
    private uint? CurrentClock()
    {
        try
        {
            if (IntegratedGameSession() is { } target && target.Unavailable() is null)
            {
                uint minute = target.Read(Catalog.Time, 2);
                if (minute < 1440)
                    return minute;
            }
        }
        catch (Exception error) when (Expected(error)) { }
        return null;
    }

    /// <summary>
    /// Mantém internamente os minutos desde a meia-noite enquanto o usuário edita em formato de 12 ou 24
    /// horas.
    /// </summary>
    private void AddClockPicker(StackPanel body, uint initial, Action<uint> changed)
    {
        uint selected = initial < 1440 ? initial : 360;
        var display = Label(PanelCatalog.FormatTime(selected, integratedClock24), 27);
        display.TextAlignment = TextAlignment.Center;
        body.Children.Add(display);
        void Choose(uint minute)
        {
            selected = minute;
            display.Text = PanelCatalog.FormatTime(selected, integratedClock24);
            changed(selected);
        }
        var hours = new UniformGrid { Columns = 2 };
        // Somar um dia menos o intervalo evita subtração negativa em uint ao passar pela meia-noite.
        hours.Children.Add(Button("− 1 hora", () => Choose((selected + 1380) % 1440)));
        hours.Children.Add(Button("+ 1 hora", () => Choose((selected + 60) % 1440)));
        body.Children.Add(hours);
        var minutes = new UniformGrid { Columns = 4 };
        minutes.Children.Add(Button("−10 min", () => Choose((selected + 1430) % 1440)));
        minutes.Children.Add(Button("−1 min", () => Choose((selected + 1439) % 1440)));
        minutes.Children.Add(Button("+1 min", () => Choose((selected + 1) % 1440)));
        minutes.Children.Add(Button("+10 min", () => Choose((selected + 10) % 1440)));
        body.Children.Add(minutes);
        if (!integratedClock24)
        {
            var periods = new UniformGrid { Columns = 2 };
            periods.Children.Add(Button("AM", () => Choose(selected % 720)));
            periods.Children.Add(Button("PM", () => Choose(selected % 720 + 720)));
            body.Children.Add(periods);
        }
        body.Children.Add(Button("Usar hora atual", () => RunIntegrated(() =>
        {
            if (CurrentClock() is uint minute)
                Choose(minute);
            else
                integrated?.SetStatus("Horário da partida indisponível.");
        })));
    }

    /// <summary>Monta a consulta ao guia preservando busca e seção ao mudar de ferramenta.</summary>
    private void ShowIntegratedGuide(StackPanel body, GuideSection section)
    {
        // A aba de entrada separa as consultas de Guia e Presentes. Cada seção lembra sua última ficha.
        var selected = guideSections.GetValueOrDefault(section, section);
        var output = Label("");
        var links = new Dictionary<string, UIElement>();
        var results = List(Array.Empty<object>(), item =>
        {
            var article = (GuideArticle)item;
            guideTitles[selected] = article.Title;
            output.Text = $"{article.Body}\n\n{article.Source}";
        }, 142);
        navigationList = results;
        var controls = new Dictionary<GuideSection, Button>();
        string query = guideQueries.GetValueOrDefault(section, "");
        void Refresh()
        {
            foreach (var (value, control) in controls)
                control.Tag = value == selected;
            output.Text = "Nenhum resultado. Tente outro nome ou limpe a busca.";
            results.ItemsSource = GuideCatalog.Articles(selected).Where(a => Matches(a.Title, query)).Cast<object>().ToArray();
            var lastTitle = guideTitles.GetValueOrDefault(selected);
            results.SelectedItem = results.Items.OfType<GuideArticle>().FirstOrDefault(a => a.Title == lastTitle)
                ?? results.Items.OfType<GuideArticle>().FirstOrDefault();
            results.Visibility = results.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        foreach (var (name, value) in new[] { ("Estratégias", GuideSection.Strategies), ("Dicas e mitos", GuideSection.Tips),
                     ("Por personagem", GuideSection.People), ("Por item", GuideSection.Items) })
        {
            controls[value] = Button(name, () => { guideSections[section] = selected = value; Refresh(); });
            links[name] = controls[value];
        }
        ArrangeBlocks(body, VisualLayout.Guide, links, 2);
        AddVirtualKeyboard(body, text => { guideQueries[section] = query = text; Refresh(); }, query);
        body.Children.Add(results);
        body.Children.Add(output);
        Refresh();
    }

    /// <summary>
    /// Combina busca por nome, acesso à ficha e seleção dos cartões permanentes de acompanhamento.
    /// </summary>
    private void ShowIntegratedVillagers(StackPanel body)
    {
        var count = Label("", 16);
        var toggle = Button("", ToggleVillagerHud);
        var search = new StackPanel();
        var rows = new StackPanel();
        var actions = new Dictionary<Villager, Button>();
        void RefreshPicker()
        {
            count.Text = trackedVillagers.Count == 1 ? "1 aldeão acompanhado" : $"{trackedVillagers.Count} aldeões acompanhados";
            toggle.Content = villagerHudVisible ? "Ocultar HUD" : "Mostrar HUD";
            foreach (var (person, control) in actions)
                control.Content = trackedVillagers.Contains(person) ? $"✓ {person.Name} · Remover" : $"+ {person.Name} · Acompanhar";
        }
        void Search(string text)
        {
            rows.Children.Clear();
            actions.Clear();
            foreach (var person in VillagerOverlay.Search(text))
            {
                var control = Button("", () => ToggleTrackedVillager(person));
                actions.Add(person, control);
                var row = new DockPanel();
                var details = Button("Ficha", () => OpenPerson(person.Name));
                DockPanel.SetDock(details, Dock.Right);
                row.Children.Add(details);
                row.Children.Add(control);
                rows.Children.Add(row);
            }
            if (actions.Count == 0)
                rows.Children.Add(Label("Nenhum aldeão encontrado."));
            RefreshPicker();
        }
        // O botão de remover no rodapé usa esta ação para atualizar a lista aberta sem apagar a busca.
        refreshVillagerPicker = RefreshPicker;
        AddVirtualKeyboard(search, text => Search(villagersQuery = text), villagersQuery, () => dashboardManualSearch = true);
        search.Children.Add(rows);
        Search(villagersQuery);
        ArrangeBlocks(body, VisualLayout.Villagers, new()
        {
            ["Acompanhamento"] = count, ["Alternar HUD"] = toggle,
            ["Instruções"] = Label("Clique para adicionar ou remover aldeões do painel de acompanhamento."),
            ["Busca e seleção"] = search,
            ["Presentes"] = Button("Consultar presentes", () => OpenIntegratedTab("Presentes")),
            ["Enciclopédia"] = Button("Enciclopédia de personagens", () => JourneyPage("Pessoas"))
        });
    }

    /// <summary>Adiciona ou remove uma pessoa da seleção e propaga a mudança para o rodapé.</summary>
    private void ToggleTrackedVillager(Villager person)
    {
        if (!trackedVillagers.Remove(person))
        {
            trackedVillagers.Add(person);
            villagerHudVisible = true;
        }
        SetVillagerHudSelection();
        refreshVillagerPicker?.Invoke();
        RunIntegrated(RefreshIntegratedData);
    }

    /// <summary>Compartilha a seleção do painel com a faixa e faz a remoção seguir o mesmo fluxo do seletor.</summary>
    private void SetVillagerHudSelection() =>
        integrated?.SetVillagerHud(trackedVillagers, villagerHudVisible, ToggleTrackedVillager);

    /// <summary>Alterna a faixa de cartões sem descartar os moradores que o usuário selecionou.</summary>
    private void ToggleVillagerHud()
    {
        villagerHudVisible = !villagerHudVisible;
        integrated?.SetVillagerHudVisibility(villagerHudVisible);
        refreshVillagerPicker?.Invoke();
        if (villagerHudVisible && !expanded)
            RunIntegrated(RefreshIntegratedData);
    }

    /// <summary>Atualiza em conjunto as localizações dos moradores acompanhados visíveis no painel.</summary>
    private void RefreshVillagerHud(GameSession? target)
    {
        if (trackedVillagers.Count == 0 || !villagerHudVisible)
            return;
        try
        {
            var readings = target?.ReadVillagers(trackedVillagers);
            integrated?.UpdateVillagerReadings(readings, readings is not null ? null : target?.SupportsFarmOverlay == false
                ? "HUD aguarda validação da build" : "Aguardando leitura estável da partida");
        }
        catch (Exception error) when (Expected(error))
        {
            integrated?.UpdateVillagerReadings(null, error.Message);
            throw;
        }
    }

    /// <summary>
    /// Monta a grade de plantio com acesso à rega, à simulação agrícola e ao balanço econômico.
    /// </summary>
    private void ShowIntegratedFarm(StackPanel body)
    {
        ArrangeBlocks(body, VisualLayout.Field, new()
        {
            ["Regar"] = WriteButton("Regar", () => RunIntegrated(() => ExecuteIntegrated(PanelCatalog.OutdoorWater, null, 0))),
            ["Planejar"] = Button("Planejar", () => ShowAgriculture(PrepareIntegratedPage("Planejar"))),
            ["Economia"] = Button("Economia", () => JourneyPage("Economia")),
            ["Ampliar mapa"] = Button("Ampliar mapa", () => integrated?.ShowFarmMap())
        }, 2);
        pageSummary = Label("Entre na área externa da fazenda.");
        body.Children.Add(pageSummary);
        integratedCropGrid = new CropGrid { Height = 180, Margin = new Thickness(3) };
        body.Children.Add(integratedCropGrid);
        body.Children.Add(Label("▬ Regar   ● Regado   ■ Colher   · Crescendo"));
        body.Children.Add(Label("Regar molha apenas os canteiros externos secos. Planejar cria uma simulação.", 13, Brushes.Wheat));
    }

    /// <summary>Prepara a grade da mina. O sorteio por célula depende de ativação explícita do jogador.</summary>
    private void ShowIntegratedMining(StackPanel body)
    {
        pageSummary = Label("Entre na mina.");
        exactSummary = Label("");
        integratedMineGrid = new UniformGrid { Columns = 10, Rows = 10, Height = 230, Margin = new Thickness(3) };
        for (int i = 0; i < MineMap.CellCount; i++)
            integratedMineGrid.Children.Add(new TextBlock { Text = "·", Foreground = Brushes.Wheat,
                TextAlignment = TextAlignment.Center, Background = new SolidColorBrush(Color.FromRgb(54, 64, 51)), Margin = new Thickness(1) });
        exactControl = Button("Ativar mapa exato nesta visita", () => RunIntegrated(() =>
        {
            if (exactControl?.CommandParameter is EffectRequest intent && QuickSessionValid(intent)) SetExact(intent);
        }));
        exactControl.IsEnabled = false;
        var exact = new StackPanel();
        exact.Children.Add(exactControl);
        exact.Children.Add(exactSummary);
        mineLegend = Label("", 13);
        var binding = new StackPanel();
        AddBindingEditor(binding, ExactAction, 0, () => 0);
        ArrangeBlocks(body, VisualLayout.Mine, new()
        {
            ["Andar"] = pageSummary, ["Mapa"] = integratedMineGrid, ["Mapa exato"] = exact,
            ["Legenda"] = mineLegend, ["Atalho"] = binding,
            ["Minérios de inverno"] = Button("Minérios de inverno", () => OpenIntegratedCheat(PanelCatalog.Mine, "Mineração"))
        });
    }

    /// <summary>Exibe as teclas dos comandos e as de navegação, bloqueando combinações já vinculadas.</summary>
    private void ShowIntegratedSettings(StackPanel body)
    {
        Link(body, "Personalizar · " + Layout.Name, () => OpenIntegratedTab(EditorTab), true);
        AddDisplaySettings(body);
        Link(body, "Teclas de atalho", () => OpenQuick("Teclas de atalho"));
        body.Children.Add(Label("Importação de perfil e editor de saves abrem janelas próprias. Use o launcher do Aurora para acessá-los.", 13));
        body.Children.Add(Label(diagnosis?.Summary ?? "Perfil não identificado."));
        body.Children.Add(Button("Revalidar instalação", () => _ = LoadProfile()));
    }

    /// <summary>Mesmo sem vínculos, ofereça um catálogo de fichas e os atalhos da moldura.</summary>
    private void ShowShortcuts(StackPanel body)
    {
        Note(body, "Escolha a ficha para configurar uma tecla de consulta ou uma de execução com valor.");
        Link(body, "Configurar um cheat", () => OpenIntegratedTab("Cheats"));
        Link(body, "Mapa exato da mina", () => OpenIntegratedTab("Mineração"));
        Note(body, "Atalhos de cheats", 19);
        if (liveBindings.Count == 0) Note(body, "Nenhum cheat associado a teclas.");
        // Exiba também os vínculos órfãos. Uma ficha removida do catálogo ainda pode ter uma tecla reservada.
        foreach (var binding in liveBindings.ToArray())
        {
            bool opens = binding.Entry.StartsWith("open:", StringComparison.Ordinal);
            string key = opens ? binding.Entry[5..] : binding.Entry;
            var entry = PanelCatalog.Entries.FirstOrDefault(x => x.Id == key);
            var field = entry?.Fields.FirstOrDefault(f => f.Address == binding.Address);
            string name = binding.Entry == ExactAction ? "Mapa exato" : field?.Name ?? entry?.Name ?? "Cheat indisponível";
            if (!opens && field is not null && field.Rule != LiveRule.Mine)
                name += " · " + FormatField(field, binding.Value);
            string command = opens ? "Abrir ficha" : "Executar";
            Note(body, $"{command} · {name} · {ShortcutSettingsWindow.Describe(binding.Chord)}");
            if (entry != null || binding.Entry == ExactAction)
                Link(body, "Editar tecla", () =>
                {
                    if (entry == null) { OpenIntegratedTab("Mineração"); return; }
                    selectedFields[entry.Id] = binding.Address;
                    OpenIntegratedCheat(entry, "Teclas de atalho");
                });
            body.Children.Add(Button("Remover", () => RunIntegrated(() => { SaveBinding(binding.Entry, binding.Address, 0, null); OpenQuick("Teclas de atalho"); })));
        }
        body.Children.Add(Label("Atalhos do painel", 20));
        foreach (var (action, name) in ShortcutSettingsWindow.Names)
        {
            string assigned = ShortcutSettingsWindow.Describe(shortcuts.GetValueOrDefault(action));
            AddShortcutChooser(body, $"{name} · {assigned}", chord =>
            {
                if (chord != null && (shortcuts.Any(pair => pair.Key != action && pair.Value == chord) ||
                    liveBindings.Any(item => item.Chord == chord) || IsGameChord(chord)))
                    throw new InvalidOperationException("Esta combinação conflita com o jogo ou outro atalho.");
                var updated = new Dictionary<Native.Shortcut, Native.KeyChord>(shortcuts);
                if (chord == null) updated.Remove(action);
                else updated[action] = chord;
                preferences.SaveShortcuts(updated);
                shortcuts = updated;
                RebuildBindings();
                RefreshShortcutHint();
                var offset = integrated?.PageOffset ?? 0;
                OpenQuick("Teclas de atalho");
                if (integrated != null) integrated.PageOffset = offset;
            });
        }
    }

    /// <summary>Converte o valor bruto em horário do port, rótulo da escolha ou número formatado.</summary>
    private string FormatField(Field field, uint value) => field.Rule == LiveRule.Clock
        ? PanelCatalog.FormatTime(value, integratedClock24)
        : field.Choices?.FirstOrDefault(c => c.Value == value)?.Label ?? value.ToString("N0");

    /// <summary>
    /// Redimensiona as grades conforme a área disponível na aba sem refazer a árvore de controles.
    /// </summary>
    private void FitToolMaps()
    {
        if (integrated is not { } w) return;
        if (integratedCropGrid is { } field)
            field.Height = dual ? Math.Clamp(Math.Min(w.ActualWidth * .48, w.ActualHeight - 780), 205, 555) : 180;
        if (integratedMineGrid is not { } mine) return;
        double side = dual ? Math.Clamp(Math.Min(w.ActualWidth - 130, w.ActualHeight - 730), 260, 530) : 230;
        if (mine.Height == side) return;
        mine.Height = side;
        mine.Width = dual ? side : double.NaN;
        double font = dual ? Math.Clamp(side / 24, 15, 21) : 14;
        foreach (TextBlock cell in mine.Children)
        {
            cell.FontSize = font;
            cell.Padding = new Thickness(0, Math.Max(0, (side / 10 - font * 1.42 - 2) / 2), 0, 0);
        }
    }

    /// <summary>Retira os dados anteriores da interface assim que uma tentativa de leitura falha.</summary>
    private void RefreshIntegratedData()
    {
        FitToolMaps();
        try { ReadIntegratedData(); }
        catch (Exception error) when (Expected(error))
        {
            ClearIntegratedData(error.Message);
            throw;
        }
    }

    /// <summary>
    /// Limpa informações transitórias e desabilita ações que dependem de dados confiáveis da partida.
    /// </summary>
    private void ClearIntegratedData(string reason)
    {
        RefreshHomeActions(game);
        integrated?.UpdateSurvey(null);
        RefreshDashboard(null, reason);
        RefreshQuickEffects(null);
        integrated?.SetMineTitle("Mineração · aguardando dados", false);
        if (homeStats is not null)
            homeStats.Visibility = Visibility.Collapsed;
        integrated?.UpdateVillagerReadings(null, reason);
        foreach (var item in integratedWriteButtons)
            item.Control.IsEnabled = false;
        integratedCropGrid?.SetTiles(null);
        if (integratedMineGrid is not null)
            integratedMineGrid.Visibility = Visibility.Collapsed;
        if (mineLegend is not null)
            mineLegend.Text = "";
        if (exactSummary is not null)
            exactSummary.Text = "";
        if (pageSummary is not null)
            pageSummary.Text = reason;
        if (fieldSummary is not null)
            fieldSummary.Text = reason;
    }

    /// <summary>
    /// Atualiza resumo, estado dos editores e grades a partir da sessão atual, respeitando os bloqueios
    /// específicos de cada ficha.
    /// </summary>
    private void ReadIntegratedData()
    {
        if (integrated is null)
            return;
        var target = IntegratedGameSession();
        if (target != null) ObserveDraftSession(target);
        string? unavailable = target is null ? diagnosis?.Summary ?? "Aguardando perfil validado do jogo" : target.Unavailable();
        if (unavailable is not null)
        {
            if (target?.JourneyAtTitle == true) target.ClearSurvey();
            ClearIntegratedData(unavailable);
            return;
        }
        if (target is null)
            return;
        // Mapa, favoritos e aldeões podem ficar à vista em qualquer aba. Atualize-os antes
        // das verificações e dos controles específicos da ferramenta aberta.
        var survey = target.ReadSurvey();
        integrated.UpdateSurvey(survey, target.Options.NoWildDog);
        RefreshDashboard(target);
        RefreshQuickEffects(target);
        RefreshVillagerHud(target);
        bool liveReady = ExactFor(target) is { LiveReady: true };
        string? blocked = !liveReady ? "Inicie o jogo pelo Aurora com Vulkan para aplicar alterações." :
            pendingLive is not null ? "Aguardando confirmação do jogo…" : null;
        if (integratedField is { } selected)
        {
            blocked ??= target.LiveBlockReason(selected);
            if (selected.Rule == LiveRule.Mine && ExactFor(target)?.LocksWinterLoot == true)
                blocked = "Desligue o mapa exato e saia deste andar para ajustar os minérios.";
            if (fieldChoices is { SelectedItem: null })
                blocked = "Selecione um item na lista.";
        }
        if (integratedEntry == PanelCatalog.OutdoorWater || integratedCropGrid is not null)
        {
            blocked ??= target.WateringBlockReason();
            if (fieldSummary is not null)
                fieldSummary.Text = blocked ?? "Regar apenas os canteiros secos da área externa.";
        }
        // A sessão já foi validada acima. Aplique as restrições da ponte apenas aos botões que a utilizam.
        foreach (var item in integratedWriteButtons)
            item.Control.IsEnabled = !item.Bridge || blocked is null;
        if (integratedTab is "Favoritos" or "Efeitos ativos") RefreshHomeActions(target);
        if (integratedTab == "Início" && pageSummary is not null)
        {
            uint time = target.Read(Catalog.Time, 2), money = target.Read(Catalog.Money, 4);
            uint stamina = target.Read(Catalog.Stamina, 2), fatigue = target.Read(Catalog.Fatigue, 2);
            pageSummary.Text = $"Ano {target.Read(Catalog.Year, 2) + 1} · Dia {target.Read(Catalog.Day, 2) + 1}";
            homeValues[0].Text = PanelCatalog.FormatTime(time, integratedClock24);
            homeValues[1].Text = $"{money:N0} G";
            homeValues[2].Text = $"Energia {stamina}";
            homeValues[3].Text = $"Fadiga {fatigue}";
            homeStats!.Columns = dual && integrated.ActualWidth > 750 ? 4 : 2;
            homeStats.Visibility = Visibility.Visible;
            RefreshHomeActions(target);
        }
        if (fieldSummary is not null && integratedField is { } field)
        {
            string availability = blocked ?? "Disponível";
            uint current = target.ReadField(field);
            fieldSummary.Text = $"Atual · {FormatField(field, current)}\n{availability}";
            if(field.Address==Catalog.Weather && undoWeather!=null)
            {
                var state=target.ForecastNow();
                uint? undo=target.ForecastUndo(state);
                if (state!=shownForecast && fieldChoices is { } selector)
                {
                    // Atualize primeiro a referência. A seleção da linha dispara outra atualização do painel.
                    shownForecast=state;
                    selector.SelectedItem=field.Choices!.FirstOrDefault(c=>c.Value==state.Tomorrow);
                }
                fieldSummary.Text=state.Summary+"\n"+(blocked??(undo.HasValue ? "Alteração válida por um dia" : "Previsão da partida"));
                undoWeather.IsEnabled=blocked==null && undo.HasValue;
            }
        }
        else if (fieldSummary is not null && integratedEntry is { Effect: not CheatEffect.None } effect)
        {
            bool active = target.Effects.HasFlag(effect.Effect);
            fieldSummary.Text = active ? "✓ Efeito ligado" : "Efeito desligado";
        }
        if (integratedCropGrid is not null && pageSummary is not null)
        {
            // O mapa geral admite posições históricas, mas a grade de rega exige uma leitura externa atual.
            var farm = survey is { InField:true } ? survey.Field?.Counts : null;
            pageSummary.Text = farm is null ? "Entre na área externa da fazenda." : $"{farm.ToWater} para regar · {farm.ToHarvest} para colher" +
                (blocked is null ? "" : "\n" + blocked);
            integratedCropGrid.SetTiles(farm?.Tiles);
        }
        if (integrated.MineVisible || integratedMineGrid is not null && pageSummary is not null)
        {
            int? floor = target.MineHudFloor();
            var map = floor is int number ? target.ReadMineMap(number) : null;
            var exact = floor is int depth ? ExactFor(target)?.Map(depth, target.InWinterMine()).Layout : null;
            string mineCaption = floor is null ? "Entre na mina." : $"{(target.InWinterMine() ? "Mina de Inverno" : "Mina da Cachoeira")} · andar {floor}";
            if (integrated.MineVisible) integrated.SetMineTitle(mineCaption, map != null);
            if (integratedMineGrid != null && pageSummary != null) pageSummary.Text = mineCaption;
            var state = quickExact;
            if (exactSummary is not null)
                exactSummary.Text = state?.Message ?? "Modo exato disponível somente pelo launcher com Vulkan.";
            if (integratedMineGrid != null) integratedMineGrid.Visibility = map is null ? Visibility.Collapsed : Visibility.Visible;
            if (mineLegend is not null)
                mineLegend.Text = map is null ? "" : "● Você · ↓ Escada · ↑ Saída · × Escavado\n" +
                    (exact is null ? "? Vale cavar" : "$ Dinheiro · P Pedra · My Mystrile · PB Power Berry\n" +
                        (exact.Winter ? "Or Oricalco · Ad Adamantita · ★ Especial" : "Cu Cobre · Ag Prata · Au Ouro"));
            for (int index = 0; index < MineMap.CellCount; index++)
            {

                // O jogador, as escadas visíveis e as casas escavadas têm precedência sobre a previsão de achados.
                string symbol = map is null ? "·" : map.PlayerCell == index ? "●" : map.Tiles[index] switch
                {
                    MineTile.Upstairs => "↑", MineTile.Downstairs => "↓", MineTile.Dug => "×",
                    _ when exact is not null && exact.Tiles[index] != MineExactCell.Unchanged => MineText(exact.Tiles[index], exact.Winter),
                    MineTile.TryDigging => "?", _ => "·"
                };
                if (integratedMineGrid != null) Paint((TextBlock)integratedMineGrid.Children[index], symbol);
                if (integrated.MineVisible) Paint((TextBlock)integrated.MineCells.Children[index], symbol);
            }

            static void Paint(TextBlock block, string symbol)
            {
                if (block.Text == symbol) return;
                block.Text = symbol;
                block.Foreground = symbol switch
                {
                    "↓" or "●" => Brushes.Black, "$" or "Au" => Brushes.Gold,
                    "My" or "Ad" or "Or" => Brushes.PaleTurquoise, "PB" or "★" => Brushes.LightPink,
                    "Cu" => Brushes.LightSalmon, _ => Brushes.Wheat
                };
                block.Background = symbol switch
                {
                    "↓" => Brushes.Gold, "●" => Brushes.PaleGreen, "·" or "×" => Brushes.DarkSlateGray,
                    _ => new SolidColorBrush(Color.FromRgb(48, 40, 34))
                };
            }
        }
    }

    /// <summary>
    /// Representa cada célula da mina com o símbolo correspondente ao tipo de terreno ou achado.
    /// </summary>
    private static string MineText(MineExactCell cell, bool winter) => cell == MineExactCell.Downstairs ? "↓" :
        winter ? (int)cell switch { 1 => "P", 2 => "$", 3 => "My", 4 => "Or", 5 => "Ad", 6 => "PB", 7 => "★", _ => "·" } : cell switch
    {
        MineExactCell.Downstairs => "↓", MineExactCell.Money => "$",
        MineExactCell.JunkOre => "P", MineExactCell.Copper => "Cu",
        MineExactCell.Silver => "Ag", MineExactCell.Gold => "Au",
        MineExactCell.Mystrile => "My", MineExactCell.PowerBerry => "PB",
        _ => "·"
    };
}
