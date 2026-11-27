using System.Net;
using System.Reflection;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;

namespace ClassicEvolution.WindowsLogin;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length is not (2 or 4) || args[0] is not ("--port" or "--probe") ||
            !int.TryParse(args[1], out int port) || port is < 1024 or > 65535 ||
            args.Length == 4 && (args[0] != "--port" || args[2] != "--display" ||
                args[3] is not ("windowed" or "maximized")))
            return 2;
        ApplicationConfiguration.Initialize();
        using var form = new LoginForm(port, args[0] == "--probe");
        if (args.Length == 4 && args[3] == "maximized")
            form.WindowState = FormWindowState.Maximized;
        Application.Run(form);
        return form.ProbeExitCode;
    }
}

internal sealed partial class LoginForm : Form
{
    private readonly TextBox _login = new() { MaxLength = 64, Width = 260 };
    private readonly TextBox _password = new() { MaxLength = 128, UseSystemPasswordChar = true, Width = 260 };
    private readonly Button _connect = new() { Text = "Sign in", AutoSize = true };
    private readonly Button _disconnect = new() { Text = "Disconnect", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { Text = "Enter your GMTest account.", AutoSize = true };
    private readonly Label _character = new() { AutoSize = true };
    private readonly TextBox _name = new() { MaxLength = 16, Width = 200 };
    private readonly ComboBox _class = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly FlowLayoutPanel _taoistPanel = new() { AutoSize=true, FlowDirection=FlowDirection.TopDown, WrapContents=false, Visible=false };
    private readonly ComboBox _taoistChoice = new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=200 };
    private readonly Button _taoistSpecialize = new() { Text="Confirm Specialization", AutoSize=true };
    private bool _taoistTraining; private int _characterLevel;
    private readonly Button _create = new() { Text = "Create Character", AutoSize = true };
    private readonly Button _select = new() { Text = "Select Character", AutoSize = true };
    private readonly Button _enter = new() { Text = "Enter World", AutoSize = true };
    private readonly Button _leave = new() { Text = "Leave World", AutoSize = true };
    private readonly FlowLayoutPanel _rebornPanel = new() { AutoSize=true, FlowDirection=FlowDirection.TopDown, WrapContents=false, Visible=false };
    private readonly Label _rebornStatus = new() { AutoSize=true };
    private readonly ComboBox _rebornClass = new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=200 };
    private readonly CheckBox _rebornConfirm = new() { Text="Confirm level 15 / zero EXP reset", AutoSize=true };
    private readonly Button _rebornExecute = new() { Text="Confirm Test Reborn", AutoSize=true };
    private readonly Button _rebornRefresh = new() { Text="Refresh Eligibility", AutoSize=true };
    private readonly Button _rebornTalk = new() { Text="Talk to Test Guide", AutoSize=true };
    private bool _rebornAvailable, _rebornEligible, _rebornNpcMode;
    private int? _rebornCount;
    private readonly Label _scene = new() { AutoSize = true };
    private readonly Label _nearby = new() { AutoSize = true, Text = "Nearby characters: none" };
    private readonly System.Windows.Forms.Timer _peerRefresh = new() { Interval = 500 };
    private readonly CollisionView _map = new() { Width = 420, Height = 420 };
    private readonly TerrainView _terrain = new() { Width = 768, Height = 512, Visible = false };
    private readonly CheckBox _followCamera = new() { Text = "Follow character", AutoSize = true, Checked = true };
    private readonly CheckBox _collisionOnly = new() { Text = "Show collision grid", AutoSize = true, Checked = true };
    private readonly Label _presentation = new() { Text = "Collision view (GMTest)", AutoSize = true };
    private bool _previewRequested;
    private readonly Dictionary<string, Button> _moves = new();
    private bool _movementEnabled, _jumpEnabled;
    private readonly NumericUpDown _jumpX = new() { Minimum=0, Maximum=65535, Width=72 };
    private readonly NumericUpDown _jumpY = new() { Minimum=0, Maximum=65535, Width=72 };
    private readonly Button _jump = new() { Text="Test Jump", AutoSize=true };
    private readonly FlowLayoutPanel _jumpPanel = new() { AutoSize=true, WrapContents=false, Visible=false };
    private readonly FlowLayoutPanel _combatPanel = new() { AutoSize=true, FlowDirection=FlowDirection.TopDown, WrapContents=false, Visible=false };
    private readonly Label _monsterLabel = new() { AutoSize=true };
    private readonly Label _playerVitals = new() { AutoSize=true, Visible=false };
    private readonly Button _retainedCure = new() { Text="Use Retained Cure", AutoSize=true, Visible=false };
    private readonly Button _retainedShield = new() { Text="Use Retained Magic Shield", AutoSize=true, Visible=false };
    private readonly Label _shieldState = new() { AutoSize=true, Visible=false };
    private readonly Button _retainedStigma = new() { Text="Use Retained Stigma", AutoSize=true, Visible=false };
    private readonly Label _stigmaState = new() { AutoSize=true, Visible=false };
    private bool _retainedStigmaAvailable,_stigmaActive;
    private bool _retainedShieldAvailable,_shieldActive;
    private bool _retainedCureAvailable;
    private int? _playerHp,_playerMaxHp;
    private Guid? _deathId;
    private bool _reviveReady;
    private readonly Button _revive = new() { Text="Revive", AutoSize=true, Visible=false };
    private readonly Label _rewardLabel = new() { AutoSize=true };
    private readonly Button _attack = new() { Text="Attack Test Monster", AutoSize=true };
    private readonly Button _refreshCombat = new() { Text="Refresh Combat", AutoSize=true };
    private sealed record Monster(uint Id,string Name,Point Position,int Health,int MaxHealth);
    private Monster? _monster;
    private bool _combatAvailable;
    private long _experience;
    private long? _silver;
    private Guid? _lastDrop;
    private readonly HashSet<Guid> _ownedDrops = new();
    private sealed record GroundChoice(Guid Id,string Name,int X,int Y)
    { public override string ToString() => $"{Name} ({X}, {Y})"; }
    private static string UpgradeLabel(JsonElement item)
    {
        static int? ReadInt(JsonElement item,string name) =>
            item.TryGetProperty(name,out var field) && field.ValueKind==JsonValueKind.Number && field.TryGetInt32(out int result)
                ? result : null;
        string label="";
        if(ReadInt(item,"plus") is int plus && ReadInt(item,"minusMagnitude") is int minus)
            label+=$" | +{plus} / {(minus==0?"0":$"-{minus}")}";
        if(ReadInt(item,"compositionProgress") is int progress &&
            ReadInt(item,"compositionThreshold") is int threshold && threshold>0)
            label+=$" | Composition {progress}/{threshold}";
        return label;
    }
    private sealed record InventoryEntry(Guid Id,string Name,int Slot,long Revision,string UpgradeText,int TemplateKey)
    { public override string ToString() => $"Slot {Slot+1}: {Name}{UpgradeText}"; }
    private readonly FlowLayoutPanel _itemsPanel=new() { AutoSize=true, FlowDirection=FlowDirection.TopDown, WrapContents=false, Visible=false };
    private readonly ComboBox _groundChoice=new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=300 };
    private readonly ListBox _inventoryList=new() { Width=300, Height=100, HorizontalScrollbar=true };
    private readonly Label _inventoryStatus=new() { AutoSize=true };
    private readonly Button _pickup=new() { Text="Pick Up", AutoSize=true };
    private readonly Button _refreshItems=new() { Text="Refresh Items", AutoSize=true };
    private int? _inventoryCapacity;
    private bool _compositionAvailable;
    private readonly FlowLayoutPanel _compositionPanel=new() {AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false};
    private readonly ComboBox _compositionDonor=new() {Width=300,DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly CheckBox _compositionConfirm=new() {Text="Consume the selected donor item",AutoSize=true};
    private readonly Button _compose=new() {Text="Compose Selected Item",AutoSize=true};
    private void ReadCompositionDonors()
    {
        Guid? selected=(_compositionDonor.SelectedItem as InventoryEntry)?.Id;
        _compositionDonor.Items.Clear();
        if(_compositionAvailable)
            _compositionDonor.Items.AddRange(_inventoryList.Items.Cast<InventoryEntry>().ToArray());
        _compositionDonor.SelectedIndex=Enumerable.Range(0,_compositionDonor.Items.Count)
            .Where(i=>((InventoryEntry)_compositionDonor.Items[i]!).Id==selected).DefaultIfEmpty(-1).First();
        _compositionConfirm.Checked=false;
    }
    private bool _scrollAvailable,_scrollAtGuide;
    private sealed record VisibleNpc(uint Id,string Name,Point Position)
    { public override string ToString() => $"{Name} ({Position.X}, {Position.Y})"; }
    private readonly FlowLayoutPanel _npcPanel=new() {AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false};
    private readonly ComboBox _npcChoice=new() {Width=300,DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly Button _npcTalk=new() {Text="Talk to NPC",AutoSize=true};
    private readonly Label _npcDialogue=new() {AutoSize=true,MaximumSize=new Size(320,0)};
    private readonly Button _npcTravel=new() {Text="Travel",AutoSize=true,Visible=false};
    private readonly Button _npcClose=new() {Text="Close NPC",AutoSize=true,Visible=false};
    private string? _travelDestination;
    private uint? _dialogueNpcId;
    private VisibleNpc? ScrollNpc => _npcChoice.Items.Cast<VisibleNpc>().FirstOrDefault(n=>n.Id==(_map.MapId==1036?5004u:1u));
    private void ClearNpcDialogue()
    {
        _scrollAtGuide=false; _travelDestination=null; _dialogueNpcId=null; _npcDialogue.Text="";
    }
    private void ReadNpcs(JsonElement view)
    {
        uint? selected=(_npcChoice.SelectedItem as VisibleNpc)?.Id;
        VisibleNpc[] npcs=view.ValueKind==JsonValueKind.Object && view.TryGetProperty("entities",out var entities)
            ? entities.EnumerateArray().Where(e=>e.GetProperty("kind").GetString()=="npc")
                .Select(e=>new VisibleNpc(e.GetProperty("id").GetUInt32(),e.GetProperty("name").GetString()??"NPC",
                    new Point(e.GetProperty("x").GetInt32(),e.GetProperty("y").GetInt32()))).ToArray() : [];
        if(!_npcChoice.Items.Cast<VisibleNpc>().SequenceEqual(npcs))
        {
            _npcChoice.Items.Clear(); _npcChoice.Items.AddRange(npcs);
            if(npcs.Length>0) _npcChoice.SelectedIndex=Math.Max(0,Array.FindIndex(npcs,n=>n.Id==selected));
        }
        if(_dialogueNpcId is uint id && !npcs.Any(n=>n.Id==id)) ClearNpcDialogue();
    }
    private readonly Button _scrollTalk=new() {Text="Talk to Test Guide (Scrolls)",AutoSize=true};
    private readonly Button _packMeteor=new() {Text="Pack Meteors",AutoSize=true};
    private readonly Button _unpackMeteor=new() {Text="Unpack Meteor Scroll",AutoSize=true};
    private readonly Button _packDb=new() {Text="Pack DragonBalls",AutoSize=true};
    private readonly Button _unpackDb=new() {Text="Unpack DragonBall Scroll",AutoSize=true};
    private InventoryEntry[] ScrollInputs(int key,int count)=>_inventoryList.Items.Cast<InventoryEntry>()
        .Where(i=>i.TemplateKey==key).OrderBy(i=>i.Slot).Take(count).ToArray();
    private async Task ConvertScrollAsync(string family,string direction,int key,int count)
    {
        var inputs=ScrollInputs(key,count);
        if(!_scrollAtGuide || inputs.Length!=count)return;
        await CommandAsync("convertScroll",new {action="convertScroll",operationId=Guid.NewGuid(),family,direction,
            inputs=inputs.Select(i=>new {itemId=i.Id,revision=i.Revision}).ToArray()});
    }
    private sealed record EquippedEntry(Guid Id,string Name,string Slot,long Revision,string UpgradeText)
    { public override string ToString() => $"{Slot}: {Name}{UpgradeText}"; }
    private readonly FlowLayoutPanel _equipmentPanel=new() { AutoSize=true, FlowDirection=FlowDirection.TopDown, WrapContents=false, Visible=false };
    private readonly ListBox _equipmentList=new() { Width=300, Height=60, HorizontalScrollbar=true };
    private readonly Button _equip=new() { Text="Equip",AutoSize=true };
    private readonly Button _unequip=new() { Text="Unequip",AutoSize=true };
    private bool _equipmentAvailable;
    private sealed record WarehouseEntry(Guid Id,string Name,int Slot,long Revision,string UpgradeText)
    { public override string ToString() => $"Slot {Slot+1}: {Name}{UpgradeText}"; }
    private readonly FlowLayoutPanel _warehousePanel=new() { AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false };
    private readonly ListBox _warehouseList=new() { Width=300,Height=80,HorizontalScrollbar=true };
    private readonly Label _warehouseGuide=new() { AutoSize=true };
    private readonly Button _deposit=new() { Text="Deposit to Warehouse",AutoSize=true };
    private readonly Button _withdraw=new() { Text="Withdraw from Warehouse",AutoSize=true };
    private bool _warehouseAvailable;
    private Point? _guidePosition;
    private sealed record TradePeer(Guid Id,string Name,Point Position)
    { public override string ToString() => $"{Name} ({Position.X}, {Position.Y})"; }
    private sealed record TradeOffer(Guid Id,Guid ItemId,Guid Sender,Guid Recipient,long Revision,bool Incoming,bool Available,string UpgradeText,string Name)
    { public override string ToString() => (Incoming?"Incoming":"Outgoing")+" — "+Name+" "+ItemId.ToString("N")[..8]+
        (Available?UpgradeText:" | Item changed — offer unavailable"); }
    private readonly FlowLayoutPanel _tradePanel=new() { AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false };
    private readonly ComboBox _tradePeers=new() { Width=300,DropDownStyle=ComboBoxStyle.DropDownList };
    private readonly ListBox _offers=new() { Width=300,Height=80,HorizontalScrollbar=true };
    private readonly Button _offer=new() { Text="Offer Selected Item",AutoSize=true }, _accept=new() { Text="Accept Trade",AutoSize=true }, _cancel=new() { Text="Cancel Trade",AutoSize=true };
    private bool _tradeAvailable;
    private readonly FlowLayoutPanel _shopPanel=new() { AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Visible=false };
    private readonly Button _buy=new() { Text="Buy Test Token",AutoSize=true }, _sell=new() { Text="Sell Selected Item",AutoSize=true };
    private long? _buyPrice,_sellPrice;
    private Guid? _shopItem;
    private Guid? _characterId;
    private bool _selected, _inWorld;
    private static readonly string[] Classes = ["Trojan", "Warrior", "Archer", "WaterTaoist", "FireTaoist", "Ninja"];
    private static readonly string ClientVersion = typeof(LoginForm).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "ClientReleaseVersion").Value ?? throw new InvalidDataException("Missing release version.");
    private readonly Uri _origin;
    private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false });
    private readonly CancellationTokenSource _lifetime = new();
    private ClientWebSocket? _socket;
    private bool _busy;
    public int ProbeExitCode { get; private set; }

    public LoginForm(int port, bool probe)
    {
        _origin = new Uri($"http://127.0.0.1:{port}/");
        Text = "Classic Evolution | Private GMTest";
        ClientSize = new Size(1190, 665);
        StartPosition = FormStartPosition.CenterScreen;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 370, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(20), AutoScroll = true };
        panel.Controls.AddRange([new Label { Text = "Classic Evolution", AutoSize = true,
            Font = new Font(Font, FontStyle.Bold) }, new Label { Text = "Account", AutoSize = true }, _login,
            new Label { Text = "Password", AutoSize = true }, _password, _connect, _disconnect, _status, _character,
            new Label { Text = "Character name", AutoSize = true }, _name,
            new Label { Text = "Class", AutoSize = true }, _class, _create, _select, _enter, _leave, _scene,
            new Label { Text = "GMTest Windows prototype. No original-client protocol.", AutoSize = true }]);
        _rebornPanel.Controls.AddRange([new Label { Text="GMTest Reborn (enabled fixtures may return equipment and retain eligible skills)", AutoSize=true },
            _rebornStatus, _rebornTalk, _rebornClass, _rebornConfirm, _rebornExecute, _rebornRefresh]);
        panel.Controls.Add(_rebornPanel);
        _taoistChoice.Items.AddRange(new object[]{"WaterTaoist","FireTaoist"}); _taoistChoice.SelectedIndex=0;
        _taoistPanel.Controls.AddRange([new Label { Text="Taoist specialization (level 40)", AutoSize=true },_taoistChoice,_taoistSpecialize]);
        panel.Controls.Add(_taoistPanel);
        _taoistSpecialize.Click += async (_,_) => await CommandAsync("specializeTaoist",new {action="specializeTaoist",chosenClass=_taoistChoice.SelectedItem as string});
        _rebornClass.SelectedIndexChanged += (_,_) => { _rebornConfirm.Checked=false; UpdateControls(); };
        _rebornConfirm.CheckedChanged += (_,_) => UpdateControls();
        _rebornTalk.Click += async (_,_) => await CommandAsync("interactNpc",new {action="interactNpc",entityId=1});
        _rebornRefresh.Click += async (_,_) => await CommandAsync("rebornEligibility",new {action="rebornEligibility"});
        _rebornExecute.Click += async (_,_) =>
        {
            if (_rebornCount is int count && _rebornClass.SelectedItem is string choice && _rebornConfirm.Checked)
                await CommandAsync("executeTestReborn",new {action="executeTestReborn",expectedRebirths=count,chosenClass=choice});
        };
        _class.Items.AddRange(Classes); _class.SelectedIndex = 0;
        _create.Click += async (_, _) => await CommandAsync("createCharacter", new { action = "createCharacter", name = _name.Text, className = _class.SelectedItem as string });
        _select.Click += async (_, _) => await CommandAsync("selectCharacter", new { action = "selectCharacter", characterId = _characterId });
        _enter.Click += async (_, _) => await CommandAsync("enterWorld", new { action = "enterWorld" });
        _leave.Click += async (_, _) => await CommandAsync("leaveWorld", new { action = "leaveWorld" });
        var worldPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true, Padding = new Padding(12) };
        worldPanel.Controls.Add(_presentation);
        worldPanel.Controls.Add(_collisionOnly);
        worldPanel.Controls.Add(_followCamera);
        _followCamera.Checked = !probe;
        _terrain.FollowCamera = _followCamera.Checked;
        _followCamera.CheckedChanged += (_,_) => { _terrain.FollowCamera=_followCamera.Checked; UpdatePresentation(); };
        worldPanel.Controls.Add(_nearby);
        worldPanel.Controls.Add(new Label { Text = "Click a visible tile to walk. Arrow keys move; Esc stops walking.", AutoSize = true });
        BindWalkInput();
        worldPanel.Controls.Add(_map);
        worldPanel.Controls.Add(_terrain);
        _collisionOnly.CheckedChanged += (_, _) => UpdatePresentation();
        var directions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        foreach (string direction in new[] { "north", "west", "south", "east" })
        {
            var button = new Button { Text = char.ToUpperInvariant(direction[0]) + direction[1..], AutoSize = true };
            button.Click += async (_, _) => await CommandAsync("move", new { action = "move", direction });
            _moves.Add(direction, button);
            directions.Controls.Add(button);
        }
        worldPanel.Controls.Add(directions);
        _jumpPanel.Controls.AddRange([new Label {Text="Target X",AutoSize=true},_jumpX,
            new Label {Text="Y",AutoSize=true},_jumpY,_jump]);
        worldPanel.Controls.Add(_jumpPanel);
        _npcPanel.Controls.AddRange([new Label {Text="Nearby NPCs (GMTest)",AutoSize=true},_npcChoice,_npcTalk,_npcDialogue,_npcTravel,_npcClose]);
        panel.Controls.Add(_npcPanel);
        _npcChoice.SelectedIndexChanged+=(_,_)=>UpdateControls();
        _npcTalk.Click+=async (_,_)=>{if(_npcChoice.SelectedItem is VisibleNpc npc) await CommandAsync("interactNpc",new {action="interactNpc",entityId=npc.Id});};
        _npcTravel.Click+=async (_,_)=>{if(_travelDestination is not null) await CommandAsync("travelNpc",new {action="travelNpc"});};
        _npcClose.Click+=async (_,_)=>await CommandAsync("closeNpc",new {action="closeNpc"});
        _combatPanel.Controls.AddRange([_monsterLabel,_rewardLabel,_playerVitals,_revive,_retainedCure,_retainedShield,_shieldState,_retainedStigma,_stigmaState,_attack,_refreshCombat]);
        _retainedStigma.Click += async (_,_) => await CommandAsync("useTestRetainedStigma",new {action="useTestRetainedStigma"});
        _retainedShield.Click += async (_,_) => await CommandAsync("useTestRetainedMagicShield",new {action="useTestRetainedMagicShield"});
        _retainedCure.Click += async (_,_) => await CommandAsync("useTestRetainedCure",new {action="useTestRetainedCure"});
        _revive.Click += async (_,_) => { if (_reviveReady && _deathId is Guid deathId) await CommandAsync("revive",new {action="revive",deathId}); };
        panel.Controls.Add(_combatPanel);
        _itemsPanel.Controls.AddRange([new Label { Text="Reserved ground items",AutoSize=true },_groundChoice,_pickup,
            _inventoryStatus,_inventoryList,_refreshItems,_scrollTalk,_packMeteor,_unpackMeteor,_packDb,_unpackDb]);
        _scrollTalk.Click+=async (_,_)=>{if(ScrollNpc is VisibleNpc npc) await CommandAsync("interactNpc",new {action="interactNpc",entityId=npc.Id});};
        _packMeteor.Click+=async (_,_)=>await ConvertScrollAsync("Meteor","Pack",7,10);
        _unpackMeteor.Click+=async (_,_)=>await ConvertScrollAsync("Meteor","Unpack",8,1);
        _packDb.Click+=async (_,_)=>await ConvertScrollAsync("DragonBall","Pack",9,10);
        _unpackDb.Click+=async (_,_)=>await ConvertScrollAsync("DragonBall","Unpack",10,1);
        _equipmentPanel.Controls.AddRange([_equip,new Label {Text="Equipment (GMTest)",AutoSize=true},_equipmentList,_unequip]);
        _itemsPanel.Controls.Add(_equipmentPanel);
        _warehousePanel.Controls.AddRange([new Label {Text="Warehouse (GMTest)",AutoSize=true},_warehouseGuide,
            _deposit,_warehouseList,_withdraw]);
        _itemsPanel.Controls.Add(_warehousePanel);
        _tradePanel.Controls.AddRange([new Label { Text="Trade (GMTest)",AutoSize=true },_tradePeers,_offer,_offers,_accept,_cancel]);
        _itemsPanel.Controls.Add(_tradePanel);
        _shopPanel.Controls.AddRange([new Label {Text="Test Guide Shop (GMTest)",AutoSize=true},_buy,_sell]);
        _itemsPanel.Controls.Add(_shopPanel);
        _compositionPanel.Controls.AddRange([new Label {Text="Test Guide Composition (GMTest): select target in Inventory and donor below.",AutoSize=true,MaximumSize=new Size(320,0)},_compositionDonor,_compositionConfirm,_compose]);
        _itemsPanel.Controls.Add(_compositionPanel);
        _compositionDonor.SelectedIndexChanged+=(_,_)=>{_compositionConfirm.Checked=false;UpdateControls();};
        _compositionConfirm.CheckedChanged+=(_,_)=>UpdateControls();
        _compose.Click+=async (_,_)=>{
            if(_compositionConfirm.Checked && _inventoryList.SelectedItem is InventoryEntry target &&
                _compositionDonor.SelectedItem is InventoryEntry donor && target.Id!=donor.Id)
                await CommandAsync("composeTestItem",new {action="composeTestItem",operationId=Guid.NewGuid(),
                    itemId=target.Id,revision=target.Revision,donors=new[]{new {itemId=donor.Id,revision=donor.Revision}}});
        };
        _tradePeers.SelectedIndexChanged+=(_,_)=>UpdateControls();
        _offers.SelectedIndexChanged+=(_,_)=>UpdateControls();
        _offer.Click+=async (_,_)=>{if(_tradePeers.SelectedItem is TradePeer peer && _inventoryList.SelectedItem is InventoryEntry item)
            await CommandAsync("offerTrade",new {action="offerTrade",recipientId=peer.Id,itemId=item.Id,revision=item.Revision});};
        _accept.Click+=async (_,_)=>{if(_offers.SelectedItem is TradeOffer {Incoming:true,Available:true} offer)
            await CommandAsync("acceptTrade",new {action="acceptTrade",senderId=offer.Sender,offerId=offer.Id});};
        _cancel.Click+=async (_,_)=>{if(_offers.SelectedItem is TradeOffer {Incoming:false} offer)
            await CommandAsync("cancelTrade",new {action="cancelTrade",offerId=offer.Id});};
        _buy.Click+=async (_,_)=>await CommandAsync("buyTestToken",new {action="buyTestToken",requestId=Guid.NewGuid()});
        _sell.Click+=async (_,_)=>{if(_inventoryList.SelectedItem is InventoryEntry item)
            await CommandAsync("sellTestToken",new {action="sellTestToken",itemId=item.Id,revision=item.Revision,requestId=Guid.NewGuid()});};
        _warehouseList.SelectedIndexChanged += (_,_) => UpdateControls();
        _deposit.Click += async (_,_) =>
        {
            if(_inventoryList.SelectedItem is InventoryEntry item)
                await CommandAsync("depositWarehouse",new {action="depositWarehouse",itemId=item.Id,revision=item.Revision});
        };
        _withdraw.Click += async (_,_) =>
        {
            if(_warehouseList.SelectedItem is WarehouseEntry item)
                await CommandAsync("withdrawWarehouse",new {action="withdrawWarehouse",itemId=item.Id,revision=item.Revision});
        };
        panel.Controls.Add(_itemsPanel);
        _inventoryList.SelectedIndexChanged += (_,_) => { _compositionConfirm.Checked=false; UpdateControls(); };
        _equipmentList.SelectedIndexChanged += (_,_) => UpdateControls();
        _equip.Click += async (_,_) =>
        {
            if(_inventoryList.SelectedItem is InventoryEntry item)
                await CommandAsync("equipItem",new {action="equipItem",itemId=item.Id,revision=item.Revision});
        };
        _unequip.Click += async (_,_) =>
        {
            if(_equipmentList.SelectedItem is EquippedEntry item)
                await CommandAsync("unequipItem",new {action="unequipItem",itemId=item.Id,revision=item.Revision});
        };
        _groundChoice.SelectedIndexChanged += (_,_) => UpdateControls();
        _pickup.Click += async (_,_) =>
        {
            if(_groundChoice.SelectedItem is GroundChoice choice)
                await CommandAsync("pickupItem",new {action="pickupItem",itemId=choice.Id});
        };
        _refreshItems.Click += async (_,_) => await CommandAsync("listInventory",new {action="listInventory"});
        _attack.Click += async (_,_) => { if(_monster is { Health: >0 } m) await CommandAsync("attackMonster",new {action="attackMonster",entityId=m.Id}); };
        _refreshCombat.Click += async (_,_) => await CommandAsync("worldView",new {action="worldView"});
        _jump.Click += async (_,_) => await CommandAsync("testJump",new {action="testJump",x=(int)_jumpX.Value,y=(int)_jumpY.Value});
        UpdateControls();
        Controls.Add(worldPanel);
        Controls.Add(panel);
        AcceptButton = _connect;
        _connect.Click += async (_, _) => await ConnectAsync();
        _disconnect.Click += (_, _) => ResetSession("Disconnected.");
        if (!probe || Environment.GetEnvironmentVariable("CQ_NATIVE_CROSS_CLIENT_PROBE")=="1")
        {
            _peerRefresh.Tick += async (_, _) => await RefreshPeersAsync();
            _peerRefresh.Start();
        }
        if (probe) { ProbeExitCode = 2; Shown += async (_, _) => await ProbeAsync(); }
    }

    private async Task ConnectAsync()
    {
        if (_busy || _socket is not null) return;
        _busy = true; _connect.Enabled = false; _status.Text = "Signing in...";
        string password = _password.Text;
        _password.Clear();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        ClientWebSocket? pending = null;
        try
        {
            using var response = await _http.PostAsJsonAsync(new Uri(_origin, "api/login"),
                new { login = _login.Text, password, clientVersion = ClientVersion }, deadline.Token);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            { _status.Text = "Invalid username or password."; return; }
            if ((int)response.StatusCode == 426)
            { _status.Text = "Client update required. Restart the Launcher to update."; return; }
            if (!response.IsSuccessStatusCode) { _status.Text = "Sign in unavailable."; return; }
            using var login = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            string ticket = login.RootElement.GetProperty("handoffToken").GetString()
                ?? throw new InvalidDataException("Missing ticket.");
            if (ticket.Length is 0 or > 256) throw new InvalidDataException("Invalid ticket.");
            pending = new ClientWebSocket();
            pending.Options.Proxy = null;
            pending.Options.SetRequestHeader("Origin", _origin.GetLeftPart(UriPartial.Authority));
            await pending.ConnectAsync(new UriBuilder(_origin) { Scheme = "ws", Path = "/session" }.Uri, deadline.Token);
            await SendAsync(pending, new { handoffToken = ticket, clientVersion = ClientVersion }, deadline.Token);
            using (var ready = await ReceiveAsync(pending, deadline.Token))
            {
                if (Status(ready) != "Connected") throw new InvalidDataException("Session refused.");
                bool training=ready.RootElement.TryGetProperty("taoistTrainingEnabled",out var flag) && flag.ValueKind==JsonValueKind.True;
                _class.Items.Clear();
                _class.Items.AddRange(training?new object[]{"Trojan","Warrior","Archer","Taoist","Ninja"}:Classes);
                _class.SelectedIndex=0;
            }
            await SendAsync(pending, new { action = "listCharacters" }, deadline.Token);
            using var list = await ReceiveAsync(pending, deadline.Token);
            if (Status(list) != "CharacterList") throw new InvalidDataException("Character list refused.");
            var character = list.RootElement.GetProperty("character");
            ShowCharacter(character);
            _socket = pending; pending = null;
            _disconnect.Enabled = true;
            _status.Text = "Connected to GMTest.";
        }
        catch (Exception ex) when (ex is HttpRequestException or WebSocketException or OperationCanceledException
            or JsonException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
        { if (!IsDisposed && !_lifetime.IsCancellationRequested) _status.Text = "Connection unavailable."; }
        finally { pending?.Dispose(); _busy = false; if (!IsDisposed) UpdateControls(); }
    }

    private void ResetSession(string message)
    {
        _socket?.Dispose(); _socket = null;
        _disconnect.Enabled = false; _connect.Enabled = !_busy;
        _characterId = null; _selected = false; _inWorld = false;
        _rebornNpcMode=false; ClearReborn(); ClearWorld(); _character.Text = ""; _status.Text = message; UpdateControls();
    }

    private void ShowCharacter(JsonElement value)
    {
        _characterId = null; _experience=0; _taoistTraining=false; _characterLevel=0;
        if (value.ValueKind == JsonValueKind.Null) { _character.Text = "No character yet."; return; }
        _characterId = value.GetProperty("id").GetGuid();
        _experience=value.GetProperty("experience").GetInt64();
        _taoistTraining=value.TryGetProperty("taoistTraining",out var training) && training.ValueKind==JsonValueKind.True;
        _characterLevel=value.GetProperty("level").GetInt32();
        int kind = value.GetProperty("class").GetInt32();
        if (_taoistTraining ? kind != -1 : kind < 0 || kind >= Classes.Length) throw new InvalidDataException("Invalid character class.");
        _character.Text = "Character: " + value.GetProperty("name").GetString() + " — " +
            (_taoistTraining?"Taoist (Training)":Classes[kind]) + " — Level " + _characterLevel;
    }

    private void ClearWorld()
    {
        StopRoute();
        _retainedStigmaAvailable=_stigmaActive=false; _stigmaState.Text="";
        _retainedShieldAvailable=_shieldActive=false; _shieldState.Text="";
        _retainedCureAvailable=false; _playerHp=_playerMaxHp=null; _playerVitals.Text=""; _deathId=null; _reviveReady=false;
        _combatAvailable=false; _monster=null; _silver=null; _lastDrop=null; _ownedDrops.Clear();
        ClearNpcDialogue(); _npcChoice.Items.Clear();
        _compositionAvailable=false; _compositionDonor.Items.Clear(); _compositionConfirm.Checked=false;
        _inventoryCapacity=null; _scrollAvailable=false; _scrollAtGuide=false; _equipmentAvailable=false; _warehouseAvailable=false; _guidePosition=null; _tradeAvailable=false; _tradePeers.Items.Clear(); _offers.Items.Clear(); _buyPrice=null; _sellPrice=null; _shopItem=null; _warehouseList.Items.Clear(); _groundChoice.Items.Clear(); _inventoryList.Items.Clear(); _equipmentList.Items.Clear(); UpdateCombatLabels();
        _movementEnabled = false; _jumpEnabled=false; _map.Clear(); _terrain.Clear(); _scene.Text = ""; _nearby.Text="Nearby characters: none"; UpdatePresentation();
    }

    private void ShowWorld(JsonElement value, bool animate = false, bool jump = false)
    {
        int x = value.GetProperty("x").GetInt32(), y = value.GetProperty("y").GetInt32();
        uint mapId = value.GetProperty("mapId").GetUInt32();
        _map.SetViewport(value.GetProperty("viewport"), x, y, mapId);
        ReadMonsters(value.GetProperty("viewport"));
        if (_map.HasView && mapId == 1002) { _terrain.SetPosition(_map.Player, animate, jump); _terrain.SetPeers(_map.PeerPositions); }
        else _terrain.Clear();
        UpdatePresentation();
        _jumpX.Value=Math.Clamp(x,0,65535); _jumpY.Value=Math.Clamp(y,0,65535);
        _scene.Text = value.GetProperty("scene").GetString() + " (" + x + ", " + y + ") — Map " + mapId;
    }

    private void UpdatePresentation()
    {
        bool ready = _terrain.CanPresent;
        bool showTerrain = ready && !_collisionOnly.Checked;
        _terrain.Visible = showTerrain;
        _map.Visible = !showTerrain;
        _collisionOnly.Enabled = ready;
        _followCamera.Enabled = _map.HasView && (_terrain.HasExpandedTerrain || ready);
        _presentation.Text = showTerrain
            ? (_terrain.HasJump ? "Local Twin City — C3 walk/jump preview (GMTest)" : _terrain.HasWalk ? "Local Twin City — C3 walk preview (GMTest)" : "Local Twin City — fixed C3 test body (GMTest)")
            : "Collision grid — green: open | purple: blocked | gold: you" + _map.PortalHint;
        if(_map.HasView) _presentation.Text += " | Click to walk; Ctrl+click to jump when enabled.";
    }

    // The existing loopback server owns opt-in asset verification and serving.
    // Limit each response and pin the already-attested bytes before image decoding.
    private async Task<Bitmap?> ReadPreviewAsync(string path, int length, string sha, Size size, CancellationToken token)
    {
        using var response = await _http.GetAsync(new Uri(_origin, path), HttpCompletionOption.ResponseHeadersRead, token);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType != "image/png" ||
            response.Content.Headers.ContentLength is long count && count != length) return null;
        using var stream = await response.Content.ReadAsStreamAsync(token);
        byte[] bytes = new byte[length];
        await stream.ReadExactlyAsync(bytes, token);
        byte[] extra = new byte[1];
        if (await stream.ReadAsync(extra, token) != 0 ||
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) != sha) return null;
        using var memory = new MemoryStream(bytes);
        using var image = Image.FromStream(memory, false, true);
        return image.Size == size ? new Bitmap(image) : null;
    }

    private async Task LoadPreviewAsync(CancellationToken token)
    {
        if (_previewRequested) return;
        _previewRequested = true;
        Bitmap? terrain = null, character = null;
        try
        {
            terrain = await ReadPreviewAsync("gmtest/terrain.png", 1925939,
                "47A6A88FB0C0D390F3F264DE8820B69CD8A9499526DFC8E91D3836973655C72E", new Size(1536, 1024), token);
            if (terrain is null) return;
            character = await ReadPreviewAsync("gmtest/character.png", 5852,
                "E89E64FB5E58424CFE7F3CF64FECB0D9E8A63A26969A31C9F88D3C6EF5987053", new Size(128, 160), token);
            if (character is null || IsDisposed || _lifetime.IsCancellationRequested) return;
            _terrain.SetImages(terrain, character);
            terrain = character = null;
            _collisionOnly.Checked = false;
            using var expanded = await ReadPreviewAsync("gmtest/terrain-expanded.png", 6487467,
                "966EB8F58F4506F642A69C21FBA37BBED6A06D406D2EBC2BE5EB1652CC30FBF1", new Size(2560,2048), token);
            if(expanded is not null && !IsDisposed && !_lifetime.IsCancellationRequested)
                _terrain.SetExpandedTerrain(new Bitmap(expanded));
            UpdatePresentation();
            // Optional animation must not prevent the verified fixed-pose fallback.
            using var walk = await ReadPreviewAsync("gmtest/walk.png", 73384,
                "2557D9AA14A7B771DF6ED332785EAA07E378239900C6FC277E0ABAB366083D2E", new Size(640,640), token);
            if (walk is not null && !IsDisposed && !_lifetime.IsCancellationRequested)
                _terrain.SetWalkAtlas(new Bitmap(walk));
            if (_jumpEnabled)
            {
                using var jump = await ReadPreviewAsync("gmtest/jump.png", 83022,
                    "0C3D93BD710F0E513148FC17A0E60C76C7C8C84F10EA184186E129C249707DB6", new Size(800,768), token);
                if (jump is not null && !IsDisposed && !_lifetime.IsCancellationRequested)
                    _terrain.SetJumpAtlas(new Bitmap(jump));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or ArgumentException or System.Runtime.InteropServices.ExternalException or OperationCanceledException)
        {
            // A missing or invalid optional image does not change world authority.
        }
        finally
        {
            terrain?.Dispose(); character?.Dispose();
            if (!IsDisposed && !_lifetime.IsCancellationRequested) UpdatePresentation();
        }
    }

    private void ReadMonsters(JsonElement view)
    {
        _monster=null; _guidePosition=null;
        ReadNpcs(view);
        _playerHp=_playerMaxHp=null; _shieldActive=false; _stigmaActive=false; _deathId=null; _reviveReady=false;
        if(view.ValueKind==JsonValueKind.Object && view.TryGetProperty("playerVitals",out var vitals))
        {
            _stigmaActive=vitals.TryGetProperty("testStigmaActive",out var stigma) && stigma.ValueKind==JsonValueKind.True;
            _stigmaState.Text=_stigmaActive?"Stigma: Active":"Stigma: Inactive";
            _shieldActive=vitals.TryGetProperty("testMagicShieldActive",out var shield) && shield.ValueKind==JsonValueKind.True;
            _shieldState.Text=_shieldActive?"Magic Shield: Active":"Magic Shield: Inactive";
            _playerHp=vitals.GetProperty("health").GetInt32(); _playerMaxHp=vitals.GetProperty("maxHealth").GetInt32();
            if (_playerHp==0 && vitals.TryGetProperty("deathId",out var death) && death.ValueKind==JsonValueKind.String && death.TryGetGuid(out Guid deathId))
            {
                _deathId=deathId;
                _reviveReady=vitals.TryGetProperty("reviveReady",out var ready) && ready.ValueKind==JsonValueKind.True;
            }
            _playerVitals.Text=$"HP {_playerHp}/{_playerMaxHp}"+(_playerHp==0?" — Defeated.":"");
        }
        ReadPeers(view);
        if(view.ValueKind==JsonValueKind.Object && view.TryGetProperty("entities",out var entities))
        {
            foreach(var e in entities.EnumerateArray())
            {
                if(e.GetProperty("kind").GetString()=="npc" && e.GetProperty("id").GetUInt32()==1)
                    _guidePosition=new Point(e.GetProperty("x").GetInt32(),e.GetProperty("y").GetInt32());
                if(e.GetProperty("kind").GetString()!="monster" ||
                   e.GetProperty("health").ValueKind!=JsonValueKind.Number) continue;
                _monster=new(e.GetProperty("id").GetUInt32(),e.GetProperty("name").GetString() ?? "Test Monster",
                    new Point(e.GetProperty("x").GetInt32(),e.GetProperty("y").GetInt32()),
                    e.GetProperty("health").GetInt32(),e.GetProperty("maxHealth").GetInt32());
                _combatAvailable=true;
            }
        }
        UpdateCombatLabels();
    }

    private void ReadPeers(JsonElement view)
    {
        TradePeer[] current = view.ValueKind == JsonValueKind.Object && view.TryGetProperty("peers", out var peers)
            ? peers.EnumerateArray().Take(16).Select(peer => new TradePeer(peer.GetProperty("id").GetGuid(),
                peer.GetProperty("name").GetString() ?? "Player",
                new Point(peer.GetProperty("x").GetInt32(), peer.GetProperty("y").GetInt32()))).ToArray()
            : [];
        _nearby.Text = current.Length == 0 ? "Nearby characters: none" :
            "Nearby characters: " + string.Join(", ", current.Select(p => p.ToString()));
        if (_tradePeers.Items.Cast<TradePeer>().SequenceEqual(current)) return;
        Guid? selected = (_tradePeers.SelectedItem as TradePeer)?.Id;
        _tradePeers.Items.Clear();
        _tradePeers.Items.AddRange(current);
        if (current.Length > 0)
            _tradePeers.SelectedIndex = Math.Max(0, Array.FindIndex(current, p => p.Id == selected));
    }

    // One outstanding request per socket. Polling is presentation-only.
    private async Task RefreshPeersAsync()
    {
        if (_routeActive || _busy || !_inWorld || !_map.HasView || _socket is not { } socket || IsDisposed) return;
        _busy = true;
        UpdateControls();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await SendAsync(socket, new { action = "worldView" }, deadline.Token);
            using var reply = await ReceiveAsync(socket, deadline.Token);
            if (Status(reply) != "WorldView") throw new InvalidDataException("Unexpected world view.");
            ApplyPeerViewport(reply.RootElement);
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or JsonException
            or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
        { if (!IsDisposed && !_lifetime.IsCancellationRequested) ResetSession("Connection unavailable."); }
        finally { _busy = false; if (!IsDisposed) UpdateControls(); }
    }

    private void ApplyPeerViewport(JsonElement value)
    {
        var view = value.GetProperty("viewport");
        int x = value.GetProperty("x").GetInt32(), y = value.GetProperty("y").GetInt32();
        if (!_map.HasView || _map.Player != new Point(x,y) ||
            (value.TryGetProperty("mapId",out var map) && map.GetUInt32()!=_map.MapId))
            throw new InvalidDataException("Unexpected world position.");
        _map.SetViewport(view, x, y, _map.MapId);
        if (_map.MapId == 1002) _terrain.SetPeers(_map.PeerPositions);
        ReadMonsters(view);
    }

    private void UpdateCombatLabels()
    {
        _monsterLabel.Text=_monster is { } m ? $"{m.Name} ({m.Position.X}, {m.Position.Y}) — HP {m.Health}/{m.MaxHealth}" : "No visible test monster.";
        _rewardLabel.Text=$"EXP: {_experience} | Silver: {(_silver?.ToString() ?? "Unavailable")}\nReserved ground items: {_ownedDrops.Count}";
    }

    private async Task ReadCombatRewardsAsync(ClientWebSocket socket,CancellationToken token)
    {
        await SendAsync(socket,new {action="readSilver"},token);
        using(var reply=await ReceiveAsync(socket,token))
            _silver=Status(reply)=="SilverBalance"?reply.RootElement.GetProperty("silver").GetInt64():null;
        await SendAsync(socket,new {action="listGroundDrops"},token);
        using(var reply=await ReceiveAsync(socket,token))
        {
            Guid? selected=(_groundChoice.SelectedItem as GroundChoice)?.Id;
            _ownedDrops.Clear(); _groundChoice.Items.Clear();
            if(Status(reply)=="GroundDrops")
                foreach(var drop in reply.RootElement.GetProperty("drops").EnumerateArray())
                    if(drop.GetProperty("reservedForYou").GetBoolean())
                    {
                        Guid id=drop.GetProperty("id").GetGuid();
                        if(_ownedDrops.Add(id)) _groundChoice.Items.Add(new GroundChoice(id,
                            drop.GetProperty("name").GetString() ?? "Test Item",
                            drop.GetProperty("x").GetInt32(),drop.GetProperty("y").GetInt32()));
                    }
            if(_groundChoice.Items.Count>0)
            {
                int index=_groundChoice.Items.Cast<GroundChoice>().ToList().FindIndex(x=>x.Id==selected);
                _groundChoice.SelectedIndex=Math.Max(0,index);
            }
        }
        await SendAsync(socket,new {action="listInventory"},token);
        using(var reply=await ReceiveAsync(socket,token)) ReadInventory(reply.RootElement,Status(reply));
        await SendAsync(socket,new {action="listEquipment"},token);
        using(var reply=await ReceiveAsync(socket,token)) ReadEquipment(reply.RootElement,Status(reply));
        await SendAsync(socket,new {action="listWarehouse"},token);
        using(var reply=await ReceiveAsync(socket,token)) ReadWarehouse(reply.RootElement,Status(reply));
        await SendAsync(socket,new {action="listTradeOffers"},token);
        using(var reply=await ReceiveAsync(socket,token))
        {
            Guid? selected=(_offers.SelectedItem as TradeOffer)?.Id;
            _tradeAvailable=Status(reply)=="TradeOffers"; _offers.Items.Clear();
            if(_tradeAvailable)
                foreach(var offer in reply.RootElement.GetProperty("offers").EnumerateArray())
                {
                    if(offer.GetProperty("state").GetString()!="Pending") continue;
                    Guid sender=offer.GetProperty("senderId").GetGuid(),recipient=offer.GetProperty("recipientId").GetGuid();
                    if(sender!=_characterId && recipient!=_characterId) throw new InvalidDataException("Unrelated trade.");
                    _offers.Items.Add(new TradeOffer(offer.GetProperty("id").GetGuid(),offer.GetProperty("itemId").GetGuid(),
                        sender,recipient,offer.GetProperty("revision").GetInt64(),recipient==_characterId,
                        !offer.TryGetProperty("itemAvailable",out var available) || available.ValueKind!=JsonValueKind.False,UpgradeLabel(offer),
                        offer.TryGetProperty("name",out var name) && name.ValueKind==JsonValueKind.String ? name.GetString()! : "GMTest item"));
                }
            if(_offers.Items.Count>0) _offers.SelectedIndex=Math.Max(0,_offers.Items.Cast<TradeOffer>().ToList().FindIndex(o=>o.Id==selected));
        }
        await SendAsync(socket,new {action="shopInfo"},token);
        using(var reply=await ReceiveAsync(socket,token))
        {
            _buyPrice=null; _sellPrice=null;
            if(Status(reply)=="ShopInfo")
            {
                _buyPrice=reply.RootElement.GetProperty("buyPrice").GetInt64();
                var sale=reply.RootElement.GetProperty("sellPrice");
                if(sale.ValueKind==JsonValueKind.Number) _sellPrice=sale.GetInt64();
            }
        }
        UpdateCombatLabels();
    }

    private void ReadInventory(JsonElement value,string? status)
    {
        Guid? selected=(_inventoryList.SelectedItem as InventoryEntry)?.Id;
        _inventoryList.Items.Clear(); _inventoryCapacity=null; _scrollAvailable=false; _compositionAvailable=false;
        if(status=="Inventory")
        {
            _inventoryCapacity=value.GetProperty("capacity").GetInt32();
            _compositionAvailable=value.TryGetProperty("compositionEnabled",out var composition)&&composition.ValueKind==JsonValueKind.True;
            _scrollAvailable=value.TryGetProperty("scrollConversionEnabled",out var enabled) && enabled.ValueKind==JsonValueKind.True;
            foreach(var item in value.GetProperty("items").EnumerateArray())
                _inventoryList.Items.Add(new InventoryEntry(item.GetProperty("id").GetGuid(),
                    item.GetProperty("name").GetString() ?? "Test Item",item.GetProperty("slot").GetInt32(),
                    item.GetProperty("revision").GetInt64(),UpgradeLabel(item),
                    item.TryGetProperty("templateKey",out var key)&&key.TryGetInt32(out int template)?template:-1));
        }
        if(_inventoryList.Items.Count>0)
            _inventoryList.SelectedIndex=Math.Max(0,_inventoryList.Items.Cast<InventoryEntry>().ToList().FindIndex(i=>i.Id==selected));
        ReadCompositionDonors();
        _inventoryStatus.Text=_inventoryCapacity is int cap ? $"Inventory: {_inventoryList.Items.Count}/{cap}" : "Inventory unavailable.";
    }

    private void ReadEquipment(JsonElement value,string? status)
    {
        Guid? selected=(_equipmentList.SelectedItem as EquippedEntry)?.Id;
        _equipmentAvailable=status=="Equipment";
        _equipmentList.Items.Clear();
        if(_equipmentAvailable)
            foreach(var item in value.GetProperty("items").EnumerateArray())
            {
                if(!item.GetProperty("equipped").GetBoolean()) throw new InvalidDataException("Unexpected equipment state.");
                _equipmentList.Items.Add(new EquippedEntry(item.GetProperty("id").GetGuid(),
                    item.GetProperty("name").GetString() ?? "Test Item",
                    item.GetProperty("equipmentSlot").GetString() ?? throw new InvalidDataException("Missing equipment slot."),
                    item.GetProperty("revision").GetInt64(),UpgradeLabel(item)));
            }
        if(_equipmentList.Items.Count>0)
            _equipmentList.SelectedIndex=Math.Max(0,_equipmentList.Items.Cast<EquippedEntry>().ToList().FindIndex(i=>i.Id==selected));
    }

    private void ReadWarehouse(JsonElement value,string? status)
    {
        Guid? selected=(_warehouseList.SelectedItem as WarehouseEntry)?.Id;
        _warehouseAvailable=status=="Warehouse";
        _warehouseList.Items.Clear();
        if(_warehouseAvailable)
            foreach(var item in value.GetProperty("items").EnumerateArray())
            {
                if(!item.GetProperty("deposited").GetBoolean()) throw new InvalidDataException("Unexpected warehouse state.");
                _warehouseList.Items.Add(new WarehouseEntry(item.GetProperty("id").GetGuid(),
                    item.GetProperty("name").GetString() ?? "Test Item",
                    item.GetProperty("slot").GetInt32(),item.GetProperty("revision").GetInt64(),UpgradeLabel(item)));
            }
        if(_warehouseList.Items.Count>0)
            _warehouseList.SelectedIndex=Math.Max(0,_warehouseList.Items.Cast<WarehouseEntry>().ToList().FindIndex(i=>i.Id==selected));
    }

    private void ClearReborn()
    {
        _rebornAvailable=false; _rebornEligible=false; _rebornCount=null;
        _rebornConfirm.Checked=false; _rebornClass.Items.Clear(); _rebornStatus.Text="";
    }

    private void ApplyRebornEligibility(JsonElement value)
    {
        ClearReborn();
        _rebornNpcMode=value.TryGetProperty("npcRequired",out var npcRequired) && npcRequired.ValueKind==JsonValueKind.True;
        if (!value.GetProperty("mutationEnabled").GetBoolean())
        {
            if(_rebornNpcMode) _rebornStatus.Text="Talk to Test Guide to begin Test Reborn.";
            return;
        }
        _rebornAvailable=true;
        int count=value.GetProperty("completedRebirths").GetInt32();
        if (count is <0 or >2) throw new InvalidDataException("Invalid Reborn count.");
        _rebornCount=count;
        _rebornEligible=value.GetProperty("eligible").GetBoolean();
        foreach (var item in value.GetProperty("availableClasses").EnumerateArray())
        {
            string? choice=item.GetString();
            if (choice is null || !Classes.Contains(choice)) throw new InvalidDataException("Invalid Reborn class.");
            _rebornClass.Items.Add(choice);
        }
        if (_rebornClass.Items.Count>0) _rebornClass.SelectedIndex=0;
        var minimum=value.GetProperty("minimumLevel");
        _rebornStatus.Text=$"Reborn: {count}/2 — "+(_rebornEligible?"Eligible":
            minimum.ValueKind==JsonValueKind.Null?"Maximum reached":$"Requires level {minimum.GetInt32()}");
    }

    private async Task ReadRebornAsync(ClientWebSocket socket,CancellationToken token)
    {
        ClearReborn();
        await SendAsync(socket,new {action="rebornEligibility"},token);
        using var response=await ReceiveAsync(socket,token);
        if (Status(response)=="RebornEligibility") ApplyRebornEligibility(response.RootElement);
    }

    private void UpdateControls()
    {
        bool connected = _socket is not null && !_busy;
        _connect.Enabled = _socket is null && !_busy;
        _disconnect.Enabled = connected;
        _name.Enabled = _class.Enabled = _create.Enabled = connected && _characterId is null;
        _select.Enabled = connected && _characterId.HasValue && !_selected && !_inWorld;
        _enter.Enabled = connected && _selected && !_inWorld;
        _leave.Enabled = connected && _inWorld;
        _taoistPanel.Visible=_selected && !_inWorld && _taoistTraining;
        _taoistSpecialize.Enabled=connected && _taoistPanel.Visible && _characterLevel>=40;
        _rebornPanel.Visible=_selected && (_rebornNpcMode ? _inWorld : !_inWorld && _rebornAvailable);
        _rebornTalk.Visible=_rebornNpcMode && _inWorld;
        _rebornTalk.Enabled=connected && _rebornTalk.Visible;
        _rebornRefresh.Enabled=connected && _rebornPanel.Visible && _rebornAvailable;
        _rebornClass.Enabled=_rebornConfirm.Enabled=_rebornRefresh.Enabled && _rebornEligible;
        _rebornExecute.Enabled=_rebornClass.Enabled && _rebornCount.HasValue && _rebornConfirm.Checked && _rebornClass.SelectedItem is string;
        _combatPanel.Visible=_inWorld && (_combatAvailable || _playerHp.HasValue);
        _playerVitals.Visible=_inWorld && _playerHp.HasValue;
        _revive.Visible=_inWorld && _playerHp==0 && _deathId.HasValue;
        _revive.Enabled=connected && _revive.Visible && _reviveReady;
        _retainedCure.Visible=_inWorld && _retainedCureAvailable && _playerHp.HasValue;
        _retainedCure.Enabled=connected && _retainedCure.Visible && _playerHp>0 && _playerHp<_playerMaxHp;
        _retainedShield.Visible=_shieldState.Visible=_inWorld && _retainedShieldAvailable && _playerHp.HasValue;
        _retainedShield.Enabled=connected && _retainedShield.Visible && _playerHp>0 && !_shieldActive;
        _retainedStigma.Visible=_stigmaState.Visible=_inWorld && _retainedStigmaAvailable && _playerHp.HasValue;
        _retainedStigma.Enabled=connected && _retainedStigma.Visible && _playerHp>0 && !_stigmaActive;
        _attack.Enabled=connected && _inWorld && _playerHp!=0 && _monster is { Health: >0 };
        _refreshCombat.Enabled=connected && _inWorld && (_combatAvailable || _playerHp.HasValue);
        _itemsPanel.Visible=_inWorld && _inventoryCapacity.HasValue;
        _groundChoice.Enabled=connected && _inWorld && _inventoryCapacity.HasValue;
        _pickup.Enabled=_groundChoice.Enabled && _groundChoice.SelectedItem is GroundChoice;
        _refreshItems.Enabled=connected && _inWorld && _inventoryCapacity.HasValue;
        _equipmentPanel.Visible=_inWorld && _equipmentAvailable && _inventoryCapacity.HasValue;
        _inventoryList.Enabled=connected && _inWorld && _inventoryCapacity.HasValue;
        _npcPanel.Visible=_inWorld && (_npcChoice.Items.Count>0 || _dialogueNpcId.HasValue);
        _npcChoice.Enabled=connected && _npcPanel.Visible;
        _npcTalk.Enabled=connected && _npcPanel.Visible && _npcChoice.SelectedItem is VisibleNpc;
        _npcTravel.Visible=_inWorld && _travelDestination is not null;
        _npcTravel.Enabled=connected && _npcTravel.Visible;
        _npcTravel.Text=_travelDestination is string dest?"Travel to "+dest:"Travel";
        _npcClose.Visible=_inWorld && _dialogueNpcId.HasValue;
        _npcClose.Enabled=connected && _npcClose.Visible;
        _scrollTalk.Visible=_inWorld && _scrollAvailable && ScrollNpc is not null;
        _scrollTalk.Text=ScrollNpc is VisibleNpc scrollNpc?$"Talk to {scrollNpc.Name} (Scrolls)":"Talk to NPC (Scrolls)";
        _scrollTalk.Enabled=connected && _scrollTalk.Visible;
        foreach(var (button,key,count) in new[]{(_packMeteor,7,10),(_unpackMeteor,8,1),(_packDb,9,10),(_unpackDb,10,1)})
        {
            button.Visible=_scrollTalk.Visible && _scrollAtGuide;
            button.Enabled=connected && button.Visible && ScrollInputs(key,count).Length==count;
        }
        _equipmentList.Enabled=connected && _inWorld && _equipmentAvailable;
        _equip.Enabled=_inventoryList.Enabled && _equipmentAvailable && _inventoryList.SelectedItem is InventoryEntry;
        _unequip.Enabled=_equipmentList.Enabled && _equipmentList.SelectedItem is EquippedEntry;
        _warehousePanel.Visible=_inWorld && _warehouseAvailable && _inventoryCapacity.HasValue;
        _warehouseList.Enabled=connected && _inWorld && _warehouseAvailable;
        _deposit.Enabled=_inventoryList.Enabled && _warehouseAvailable && _inventoryList.SelectedItem is InventoryEntry;
        _withdraw.Enabled=_warehouseList.Enabled && _warehouseList.SelectedItem is WarehouseEntry;
        _tradePanel.Visible=_inWorld && _tradeAvailable && _inventoryCapacity.HasValue;
        _tradePeers.Enabled=connected && _inWorld && _tradeAvailable;
        _offers.Enabled=_tradePeers.Enabled;
        _offer.Enabled=_tradePeers.Enabled && _tradePeers.SelectedItem is TradePeer && _inventoryList.SelectedItem is InventoryEntry;
        _accept.Enabled=_offers.Enabled && _offers.SelectedItem is TradeOffer {Incoming:true,Available:true};
        _cancel.Enabled=_offers.Enabled && _offers.SelectedItem is TradeOffer {Incoming:false};
        _compositionPanel.Visible=_inWorld && _compositionAvailable && _inventoryCapacity.HasValue;
        _compositionDonor.Enabled=connected && _compositionPanel.Visible;
        bool distinctCompositionItems=_inventoryList.SelectedItem is InventoryEntry target &&
            _compositionDonor.SelectedItem is InventoryEntry donor && target.Id!=donor.Id;
        _compositionConfirm.Enabled=_compositionDonor.Enabled && distinctCompositionItems;
        _compose.Enabled=_compositionConfirm.Enabled && _compositionConfirm.Checked;
        _shopPanel.Visible=_inWorld && _buyPrice.HasValue && _inventoryCapacity.HasValue;
        _buy.Enabled=connected && _inWorld && _buyPrice.HasValue;
        _sell.Enabled=connected && _inWorld && _sellPrice.HasValue && _inventoryList.SelectedItem is InventoryEntry;
        _buy.Text=_buyPrice is long price?$"Buy Test Token ({price} Silver)":"Buy Test Token";
        _sell.Text=_sellPrice is long sale?$"Sell Selected Item ({sale} Silver)":"Sell Selected Item";
        _warehouseGuide.Text=_guidePosition is Point guide ? $"Visit Test Guide ({guide.X}, {guide.Y}) to move items." : "Visit Test Guide to move items.";
        _jumpPanel.Visible=_inWorld && _jumpEnabled;
        _jump.Enabled=_jumpX.Enabled=_jumpY.Enabled=connected && _inWorld && _jumpEnabled && _map.HasView && _playerHp!=0;
        foreach (var button in _moves.Values) button.Enabled = connected && _inWorld && _movementEnabled && _map.HasView && _playerHp!=0;
    }

    private async Task CommandAsync(string action, object command, bool routeStep = false)
    {
        if (!routeStep) StopRoute();
        if (_busy || _socket is not { } socket) return;
        if(action is "move" or "testJump" or "enterWorld" or "leaveWorld" or "selectCharacter" or "executeTestReborn" or "revive" or "attackMonster" or "useTestSkill" or "interactNpc" or "travelNpc" or "closeNpc") ClearNpcDialogue();
        _busy = true; UpdateControls();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        deadline.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            await SendAsync(socket, command, deadline.Token);
            using var reply = await ReceiveAsync(socket, deadline.Token);
            var value = reply.RootElement;
            string? status = Status(reply);
            if (status == "Error")
            {
                if(_rebornNpcMode && action is "move" or "testJump") { ClearReborn(); _rebornStatus.Text="Talk to Test Guide to begin Test Reborn."; }
                _status.Text = value.GetProperty("message").GetString() ?? "Request denied.";
                return;
            }
            switch (action, status)
            {
                case ("createCharacter", "CharacterCreated"):
                    ShowCharacter(value.GetProperty("character")); _status.Text = "Character created."; break;
                case ("selectCharacter", "CharacterSelected"):
                    ShowCharacter(value.GetProperty("character")); _selected = true;
                    await ReadRebornAsync(socket,deadline.Token);
                    _status.Text = "Character selected."; break;
                case ("specializeTaoist", "TaoistSpecialized"):
                    ShowCharacter(value.GetProperty("character"));
                    await ReadRebornAsync(socket,deadline.Token);
                    _status.Text="Taoist specialization completed."; break;
                case ("enterWorld", "WorldEntered"):
                    ClearReborn();
                    ShowCharacter(value.GetProperty("character"));
                    ShowWorld(value);
                    _movementEnabled = value.GetProperty("movementEnabled").GetBoolean();
                    _jumpEnabled = value.TryGetProperty("jumpEnabled",out var enabled) && enabled.ValueKind==JsonValueKind.True;
                    _inWorld = true;
                    _retainedStigmaAvailable=value.TryGetProperty("retainedStigmaEnabled",out var stigmaEnabled) && stigmaEnabled.ValueKind==JsonValueKind.True;
                    _retainedShieldAvailable=value.TryGetProperty("retainedMagicShieldEnabled",out var shieldEnabled) && shieldEnabled.ValueKind==JsonValueKind.True;
                    _retainedCureAvailable=value.TryGetProperty("retainedCureEnabled",out var cureEnabled) && cureEnabled.ValueKind==JsonValueKind.True;
                    if (_map.MapId == 1002 && _map.HasView) await LoadPreviewAsync(deadline.Token);
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text = "Entered GMTest world."; break;
                case ("travelNpc","WorldTraveled"):
                    // The server owns destinations and rotates the World lease.
                    // Do not carry the previous map's NPC, monster or presentation state.
                    ClearNpcDialogue(); ClearReborn(); _combatAvailable=false; _lastDrop=null;
                    ShowWorld(value);
                    if(_map.MapId==1002 && _map.HasView) await LoadPreviewAsync(deadline.Token);
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Travel completed."; break;
                case ("closeNpc","NpcClosed"):
                    ClearNpcDialogue(); ClearReborn(); _status.Text="NPC dialogue closed."; break;
                case ("move", "WorldMoved"):
                    if(_rebornNpcMode) { ClearReborn(); _rebornStatus.Text="Talk to Test Guide to begin Test Reborn."; }
                    ShowWorld(value, animate: true);
                    if(_inventoryCapacity.HasValue) await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text = "Moved."; break;
                case ("testJump","WorldJumped"):
                    if(_rebornNpcMode) { ClearReborn(); _rebornStatus.Text="Talk to Test Guide to begin Test Reborn."; }
                    ShowWorld(value, jump: true);
                    if(_inventoryCapacity.HasValue) await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Test jump accepted."; break;
                case ("attackMonster","MonsterAttackDenied"):
                    _status.Text=value.GetProperty("message").GetString() ?? "Attack denied."; break;
                case ("attackMonster","MonsterHit"):
                    ReadMonsters(value.GetProperty("viewport"));
                    if(value.TryGetProperty("totalExperience",out var total)) _experience=total.GetInt64();
                    if(value.TryGetProperty("drop",out var drop)) _lastDrop=drop.GetProperty("id").GetGuid();
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=value.GetProperty("defeated").GetBoolean()?"Test monster defeated.":"Test monster hit.";
                    break;
                case ("useTestRetainedStigma","RetainedStigmaApplied"):
                    ReadMonsters(value.GetProperty("viewport"));
                    _status.Text="Retained Stigma applied."; break;
                case ("useTestRetainedStigma","RetainedStigmaDenied"):
                    _status.Text="Retained Stigma unavailable."; break;
                case ("useTestRetainedMagicShield","RetainedMagicShieldApplied"):
                    ReadMonsters(value.GetProperty("viewport"));
                    _status.Text="Retained Magic Shield applied."; break;
                case ("useTestRetainedMagicShield","RetainedMagicShieldDenied"):
                    _status.Text="Retained Magic Shield unavailable."; break;
                case ("useTestRetainedCure","RetainedCureApplied"):
                    ReadMonsters(value.GetProperty("viewport"));
                    _status.Text="Retained Cure applied."; break;
                case ("useTestRetainedCure","RetainedCureDenied"):
                    _status.Text="Retained Cure unavailable."; break;
                case ("revive","PlayerRevived"):
                    ClearNpcDialogue(); ClearReborn();
                    ShowWorld(value);
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Revived."; break;
                case ("revive","ReviveDenied"):
                    _status.Text=value.GetProperty("message").GetString() ?? "Revive unavailable."; break;
                case ("worldView","WorldView"):
                    ApplyPeerViewport(value);
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Combat refreshed."; break;
                case ("pickupItem","ItemPickedUp"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Item picked up."; break;
                case ("pickupItem","PickupDenied"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=value.GetProperty("message").GetString() ?? "Pickup denied."; break;
                case ("listInventory","Inventory"):
                case ("listInventory","InventoryDenied"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Items refreshed."; break;
                case ("equipItem","ItemEquipped"):
                case ("unequipItem","ItemUnequipped"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=status=="ItemEquipped"?"Item equipped.":"Item unequipped."; break;
                case ("equipItem","EquipmentDenied"):
                case ("unequipItem","EquipmentDenied"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Equipment move denied."; break;
                case ("composeTestItem","ItemComposed"):
                case ("composeTestItem","CompositionDenied"):
                    _compositionConfirm.Checked=false;
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=status=="ItemComposed"?"Composition completed.":"Composition denied: check Test Guide proximity and item compatibility."; break;
                case ("convertScroll","ScrollConverted"):
                case ("convertScroll","ScrollConversionDenied"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=status=="ScrollConverted"?"Scroll conversion completed.":"Scroll conversion denied: check dialogue, materials and space."; break;
                case ("depositWarehouse","ItemDeposited"):
                case ("withdrawWarehouse","ItemWithdrawn"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=status=="ItemDeposited"?"Item deposited.":"Item withdrawn."; break;
                case ("depositWarehouse","WarehouseDenied"):
                case ("withdrawWarehouse","WarehouseDenied"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text="Warehouse move denied."; break;
                case ("offerTrade","TradeOffered"):
                case ("acceptTrade","TradeAccepted"):
                case ("cancelTrade","TradeCancelled"):
                case ("offerTrade","TradeDenied"):
                case ("acceptTrade","TradeDenied"):
                case ("cancelTrade","TradeDenied"):
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=status switch {"TradeOffered"=>"Trade offered.","TradeAccepted"=>"Trade accepted.","TradeCancelled"=>"Trade cancelled.",_=>"Trade denied."}; break;
                case ("buyTestToken","ShopPurchased"):
                case ("sellTestToken","ShopSold"):
                case ("buyTestToken","ShopDenied"):
                case ("sellTestToken","SaleDenied"):
                    if(status is "ShopPurchased" or "ShopSold") _shopItem=value.GetProperty("itemId").GetGuid();
                    await ReadCombatRewardsAsync(socket,deadline.Token);
                    _status.Text=status switch {"ShopPurchased"=>"Item purchased.","ShopSold"=>"Item sold.",_=>"Shop request denied."}; break;
                case ("leaveWorld", "WorldLeft"):
                    _inWorld = false; ClearWorld();
                    if(_taoistTraining)
                    {
                        await SendAsync(socket,new {action="selectCharacter",characterId=_characterId},deadline.Token);
                        using var fresh=await ReceiveAsync(socket,deadline.Token);
                        if(Status(fresh)!="CharacterSelected") throw new InvalidDataException("Character refresh failed.");
                        ShowCharacter(fresh.RootElement.GetProperty("character"));
                    }
                    await ReadRebornAsync(socket,deadline.Token);
                    _status.Text = "Left GMTest world."; break;
                case ("interactNpc", "NpcDialogue"):
                    _dialogueNpcId=value.GetProperty("entityId").GetUInt32();
                    _scrollAtGuide=value.TryGetProperty("scrollConversionAvailable",out var scroll)&&scroll.ValueKind==JsonValueKind.True;
                    _travelDestination=value.TryGetProperty("travelDestination",out var destination)&&destination.ValueKind==JsonValueKind.String
                        ? destination.GetString():null;
                    string title=value.GetProperty("title").GetString()??"NPC";
                    _npcDialogue.Text=title+": "+value.GetProperty("text").GetString();
                    await ReadRebornAsync(socket,deadline.Token);
                    _status.Text=title+" dialogue opened."; break;
                case ("interactNpc", "NpcInteractionDenied"):
                    ClearNpcDialogue();
                    ClearReborn(); _rebornStatus.Text="Move next to Test Guide.";
                    _status.Text="NPC unavailable. Move next to a test NPC."; break;
                case ("rebornEligibility", "RebornEligibility"):
                    ApplyRebornEligibility(value); break;
                case ("executeTestReborn", "RebornCompleted"):
                    if(value.GetProperty("character").GetProperty("id").GetGuid()!=_characterId)
                        throw new InvalidDataException("Unexpected Reborn identity.");
                    ShowCharacter(value.GetProperty("character"));
                    if(value.TryGetProperty("worldLeft",out var worldLeft) && worldLeft.ValueKind==JsonValueKind.True)
                    { _inWorld=false; ClearWorld(); }
                    await ReadRebornAsync(socket,deadline.Token);
                    _status.Text="Test Reborn completed."; break;
                case ("rebornEligibility", "RebornDenied"):
                case ("executeTestReborn", "RebornDenied"):
                    ClearReborn();
                    await ReadRebornAsync(socket,deadline.Token);
                    _status.Text="Reborn denied."; break;
                default: throw new InvalidDataException("Unexpected response.");
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or JsonException
            or InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
        { if (!IsDisposed && !_lifetime.IsCancellationRequested) ResetSession("Connection unavailable."); }
        finally { _busy = false; if (!IsDisposed) UpdateControls(); }
    }

    private async Task ProbeAsync()
    {
        string? output = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_OUTPUT");
        try
        {
            if (Environment.GetEnvironmentVariable("CQ_NATIVE_WALK_INPUT_PROBE")=="1")
            {
                await ProbeWalkInputAsync(output);
                return;
            }
            if (Environment.GetEnvironmentVariable("CQ_NATIVE_CROSS_CLIENT_PROBE")=="1")
            {
                await ProbeCrossClientAsync(output);
                return;
            }
            if (Environment.GetEnvironmentVariable("CQ_NATIVE_STIGMA_PROBE")=="1")
            {
                await ProbeStigmaAsync(output);
                return;
            }
            if (Environment.GetEnvironmentVariable("CQ_NATIVE_SHIELD_PROBE")=="1")
            {
                await ProbeShieldAsync(output);
                return;
            }
            if (Environment.GetEnvironmentVariable("CQ_NATIVE_CURE_PROBE")=="1")
            {
                await ProbeCureAsync(output);
                return;
            }
            if (Environment.GetEnvironmentVariable("CQ_NATIVE_REBORN_PROBE")=="1")
            {
                await ProbeRebornAsync(output);
                return;
            }
            _login.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN")
                ?? throw new InvalidOperationException();
            _password.Text = "intentionally-invalid-test-password";
            _connect.PerformClick();
            await UntilAsync("Invalid username or password.");
            if (_password.Text.Length != 0 || _disconnect.Enabled) throw new InvalidOperationException();
            _password.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD")
                ?? throw new InvalidOperationException();
            _connect.PerformClick();
            await UntilAsync("Connected to GMTest.");
            if (_character.Text != "No character yet." || !_disconnect.Enabled || _password.Text.Length != 0)
                throw new InvalidOperationException();
            _name.Text = "N" + Guid.NewGuid().ToString("N")[..12];
            _class.SelectedItem = "Ninja";
            _create.PerformClick();
            await UntilAsync("Character created.");
            Guid created = _characterId ?? throw new InvalidOperationException();
            string description = _character.Text;
            if (!description.Contains("Ninja") || !_select.Enabled || _enter.Enabled) throw new InvalidOperationException();
            _select.PerformClick();
            await UntilAsync("Character selected.");
            _enter.PerformClick();
            await UntilAsync("Entered GMTest world.");
            if (!_leave.Enabled || _enter.Enabled || _scene.Text.Length == 0) throw new InvalidOperationException();
            await ProbeJumpAsync(output);
            await ProbeTerrainAndMovementAsync(output);
            _leave.PerformClick();
            await UntilAsync("Left GMTest world.");
            if (_scene.Text.Length != 0 || !_enter.Enabled || _map.HasView || _terrain.CanPresent || _terrain.Visible || _terrain.WalkFrame != -1 || _terrain.JumpFrame != -1 || _jumpPanel.Visible || _jump.Enabled || _moves.Values.Any(b => b.Enabled)) throw new InvalidOperationException();
            _disconnect.PerformClick();
            await UntilAsync("Disconnected.");
            _password.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
            _connect.PerformClick();
            await UntilAsync("Connected to GMTest.");
            if (_characterId != created || _character.Text != description || !_select.Enabled) throw new InvalidOperationException();
            _select.PerformClick();
            await UntilAsync("Character selected.");
            _enter.PerformClick();
            await UntilAsync("Entered GMTest world.");
            await ProbeCombatAsync(created);
            await ProbePickupAsync(created);
            await ProbeEquipmentAsync(created);
            await ProbeWarehouseAsync(created);
            await ProbeTradeAndShopAsync(created);
            _leave.PerformClick();
            await UntilAsync("Left GMTest world.");
            if(_combatPanel.Visible || _attack.Enabled || _ownedDrops.Count!=0 || _silver.HasValue || _itemsPanel.Visible || _pickup.Enabled || _inventoryList.Items.Count!=0 || _equipmentPanel.Visible || _equipmentList.Items.Count!=0 || _equip.Enabled || _unequip.Enabled || _warehousePanel.Visible || _warehouseList.Items.Count!=0 || _deposit.Enabled || _withdraw.Enabled)
                throw new InvalidDataException("Combat state leaked on leave.");
            _disconnect.PerformClick();
            await UntilAsync("Disconnected.");
            if (!_connect.Enabled || _disconnect.Enabled) throw new InvalidOperationException();
            if (output is null) throw new InvalidOperationException();
            File.WriteAllText(output, JsonSerializer.Serialize(new { status = "PASS", nativeWinForms = true,
                invalidLoginRejected = true, validLogin = true, handoffAccepted = true, characterList = true,
                passwordCleared = true, disconnect = true, characterCreate = true, characterSelect = true,
                worldEntry = true, worldLeave = true, reconnectSameCharacter = true,
                physicalMap = _probeMapId, acceptedSteps = _probeSteps, blockedStep = _probeBlocked, renderedMarker = true,
                terrainRendered = true, characterRendered = true, terrainMoved = true, terrainCleared = true,
                terrainBefore = _terrainBefore, terrainAfter = _terrainAfter,
                walkRendered = true, walkDistinctFrames = _walkFrames, walkBlockedUnchanged = true, walkCleared = true, testJumpAccepted=true, testJumpCooldownDenied=true, testJumpRangeDenied=true, testJumpBlockedDenied=_probeJumpBlocked, jumpDistinctFrames=_jumpFrames, jumpFinalLanding=true, jumpCleared=true, combatHp=_combatHp, combatExperience=_combatExperience, combatSilver=_combatSilver, combatDropPersisted=true, combatRangeDenied=true, pickupRangeDenied=true, pickupSameIdentity=true, pickupReplayIdempotent=true, inventoryReconnect=true, equipmentSameIdentity=true, equipmentRevisionFenced=true, equipmentReconnect=true, unequipReconnect=true, equipmentRevisions=_equipmentRevisions, warehouseRangeDenied=true, warehouseStaleDenied=true, warehouseReconnect=true, warehouseSameIdentity=true, warehouseRevisions=_warehouseRevisions, tradeCancel=true, tradeSameIdentity=true, tradeReconnect=true, shopBuy=true, shopSell=true, shopSilver=_shopSilver }));
            ProbeExitCode = 0;
        }
        catch (Exception ex) { if (output is not null) File.WriteAllText(output,
            JsonSerializer.Serialize(new { status = "FAIL", errorType = ex.GetType().Name, stage = _status.Text, walkProbeStage = _walkProbeStage, routeActive = _routeActive, busy = _busy, playerX = _map.Player.X, playerY = _map.Player.Y })); }
        finally { Close(); }
    }

    private async Task ProbeCrossClientAsync(string? output)
    {
        string root = Environment.GetEnvironmentVariable("CQ_NATIVE_CROSS_CLIENT_DIR") ?? throw new InvalidOperationException();
        string name = Environment.GetEnvironmentVariable("CQ_NATIVE_CROSS_CLIENT_NAME") ?? throw new InvalidOperationException();
        string other = Environment.GetEnvironmentVariable("CQ_NATIVE_CROSS_CLIENT_PEER") ?? throw new InvalidOperationException();
        async Task Wait(Func<bool> ready, string stage)
        {
            var until = DateTime.UtcNow.AddSeconds(25);
            while (!ready())
            {
                if (DateTime.UtcNow >= until) throw new InvalidDataException(stage);
                await Task.Delay(50);
            }
        }
        void Mark(string marker) => File.WriteAllText(Path.Combine(root,marker), "ready");
        async Task Await(string marker) => await Wait(() => File.Exists(Path.Combine(root,marker)),marker);
        async Task Click(Button button, string status)
        {
            await Wait(() => !_busy && button.Enabled, status+" control");
            _status.Text="Working...";
            button.PerformClick();
            await UntilAsync(status);
        }
        async Task SignIn()
        {
            _login.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN") ?? throw new InvalidOperationException();
            _password.Text = Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
            await Click(_connect,"Connected to GMTest.");
        }
        bool Sees(int x,int y) => _nearby.Text.Contains(other+$" ({x}, {y})",StringComparison.Ordinal)
            && _map.PeerPositions.Contains(new Point(x,y));
        await SignIn();
        _name.Text=name; _class.SelectedItem="Warrior";
        await Click(_create,"Character created.");
        Guid character = _characterId ?? throw new InvalidOperationException();
        await Click(_select,"Character selected.");
        await Click(_enter,"Entered GMTest world.");
        if (Environment.GetEnvironmentVariable("CQ_NATIVE_CROSS_CLIENT_TRADE")=="1")
        {
        if (_map.MapId!=1002 || !_terrain.Visible || !_tradeAvailable ||
            _monster is not {Health:3} monster || _inventoryList.Items.Count!=0)
            throw new InvalidDataException("Trade fixture not ready.");
        async Task Approach(Point target)
        {
            var queue=new Queue<(Point p,string[] steps)>();
            var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
            while(queue.TryDequeue(out var node))
            {
                if(Math.Abs(node.p.X-target.X)+Math.Abs(node.p.Y-target.Y)<=1)
                {
                    foreach(string dir in node.steps) await Click(_moves[dir],"Moved.");
                    return;
                }
                if(node.steps.Length>=8) continue;
                foreach(string dir in new[]{"north","south","east","west"})
                {
                    Point p=CollisionView.Step(node.p,dir);
                    if(_map.TileAt(p)=='.' && seen.Add(p)) queue.Enqueue((p,[..node.steps,dir]));
                }
            }
            throw new InvalidDataException("No approach.");
        }
        await Approach(monster.Position);
        for(int hp=2;hp>=0;hp--)
        {
            await Click(_attack,hp==0?"Test monster defeated.":"Test monster hit.");
            if(_monster?.Health!=hp) throw new InvalidDataException("Monster health mismatch.");
        }
        if(_groundChoice.SelectedItem is not GroundChoice drop || _ownedDrops.Count!=1)
            throw new InvalidDataException("No earned drop.");
        await Approach(new Point(drop.X,drop.Y));
        await Click(_pickup,"Item picked up.");
        if(_inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry original ||
            original.Id!=drop.Id || _ownedDrops.Count!=0)
            throw new InvalidDataException("Pickup mismatch.");
        await Click(_leave,"Left GMTest world.");
        await Click(_enter,"Entered GMTest world.");
        if(_map.Player!=new Point(430,380) || !Equals(_inventoryList.Items[0],original))
            throw new InvalidDataException("Reentry mismatch.");
        File.WriteAllText(Path.Combine(root,"item.json"),JsonSerializer.Serialize(new {id=original.Id,revision=original.Revision}));
        Mark("native-ready");
        await Await("browser-ready");
        await Wait(()=>_tradePeers.Items.Cast<TradePeer>().Any(p=>p.Name==other),"Browser peer unavailable.");
        _tradePeers.SelectedItem=_tradePeers.Items.Cast<TradePeer>().Single(p=>p.Name==other);
        _inventoryList.SelectedItem=original;
        await Click(_offer,"Trade offered.");
        if(_offers.SelectedItem is not TradeOffer offer || offer.ItemId!=original.Id ||
            _inventoryList.Items.Count!=1 || !Equals(_inventoryList.Items[0],original))
            throw new InvalidDataException("Offer ownership mismatch.");
        Mark("native-offered");
        await Await("browser-accepted");
        await Click(_refreshCombat,"Combat refreshed.");
        if(_inventoryList.Items.Count!=0 || _offers.Items.Count!=0)
            throw new InvalidDataException("Sender still owns item or offer.");
        await Click(_leave,"Left GMTest world.");
        await Click(_disconnect,"Disconnected.");
        await SignIn();
        if(_characterId!=character) throw new InvalidDataException("Sender identity mismatch.");
        await Click(_select,"Character selected.");
        await Click(_enter,"Entered GMTest world.");
        if(_inventoryList.Items.Count!=0 || _offers.Items.Count!=0)
            throw new InvalidDataException("Sender ownership returned.");
        Mark("native-reconnected");
        await Await("browser-reconnected");
        await Click(_leave,"Left GMTest world.");
        await Click(_disconnect,"Disconnected.");
        File.WriteAllText(output ?? throw new InvalidOperationException(),JsonSerializer.Serialize(new {
            status="PASS", nativeWinForms=true, mapId=1002, earnedDrop=true, sameItemId=original.Id,
            originalRevision=original.Revision, senderEmptyAfterAccept=true, senderEmptyAfterReconnect=true }));
        ProbeExitCode=0;
            return;
        }
        if (_map.MapId!=1002 || _map.Player!=new Point(430,380) || !_terrain.Visible)
            throw new InvalidDataException("Physical map unavailable.");
        Mark("native-ready");
        await Await("browser-moved");
        await Wait(() => Sees(431,380),"Browser peer movement");
        using (var bitmap = new Bitmap(_terrain.Width,_terrain.Height))
        {
            _terrain.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
            Point p=TerrainView.Project(new Point(431,380));
            int blue=0;
            for(int y=p.Y-10;y<=p.Y+10;y++) for(int x=p.X-10;x<=p.X+10;x++)
                if(bitmap.GetPixel(x,y).ToArgb()==Color.FromArgb(112,191,255).ToArgb()) blue++;
            if(blue<5) throw new InvalidDataException("Peer terrain marker not rendered.");
            bitmap.Save(Path.Combine(root,"native-peer.png"));
        }
        await Click(_moves["south"],"Moved.");
        if (_map.Player!=new Point(430,381)) throw new InvalidDataException("Native move missing.");
        Mark("native-moved");
        await Await("browser-saw");
        await Click(_leave,"Left GMTest world.");
        await Click(_disconnect,"Disconnected.");
        if (_map.HasView || _nearby.Text!="Nearby characters: none") throw new InvalidDataException("Stale peers.");
        Mark("native-left");
        await Await("browser-saw-leave");
        await SignIn();
        if(_characterId!=character) throw new InvalidDataException("Identity not persisted.");
        await Click(_select,"Character selected.");
        await Click(_enter,"Entered GMTest world.");
        Mark("native-reentered");
        await Await("browser-left");
        await Wait(() => _map.PeerPositions.Count==0 && _nearby.Text=="Nearby characters: none","Browser peer removal");
        await Click(_leave,"Left GMTest world.");
        await Click(_disconnect,"Disconnected.");
        File.WriteAllText(output ?? throw new InvalidOperationException(),JsonSerializer.Serialize(new {
            status="PASS", nativeWinForms=true, mapId=1002, browserPeerMoved=true,
            nativePeerTerrainPixels=true, nativeMovement=true, sameCharacterAfterReconnect=true,
            browserLeaveCleared=true }));
        ProbeExitCode=0;
    }

    private async Task ProbeStigmaAsync(string? output)
    {
        _login.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN") ?? throw new InvalidOperationException();
        _password.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
        _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
        _select.PerformClick(); await UntilAsync("Character selected.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if(!_retainedStigma.Visible || !_retainedStigma.Enabled || _stigmaActive || _monster is not { Health:3 } monster)
            throw new InvalidDataException("Retained Stigma entry state invalid.");
        var queue=new Queue<(Point p,string[] steps)>();
        var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
        string[]? route=null;
        while(queue.TryDequeue(out var node))
        {
            if(Math.Abs(node.p.X-monster.Position.X)+Math.Abs(node.p.Y-monster.Position.Y)<=1){route=node.steps;break;}
            if(node.steps.Length>=8) continue;
            foreach(string direction in new[]{"north","south","east","west"})
            {
                Point next=CollisionView.Step(node.p,direction);
                if(_map.TileAt(next)=='.' && seen.Add(next))queue.Enqueue((next,[..node.steps,direction]));
            }
        }
        if(route is null)throw new InvalidDataException("No monster approach.");
        foreach(string direction in route){_moves[direction].PerformClick();await UntilAsync("Moved.");}
        _retainedStigma.PerformClick(); await UntilAsync("Retained Stigma applied.");
        if(!_stigmaActive || _retainedStigma.Enabled || _stigmaState.Text!="Stigma: Active")
            throw new InvalidDataException("Stigma activation not projected.");
        _attack.PerformClick(); await UntilAsync("Test monster hit.");
        if(_monster?.Health!=1 || !_stigmaActive)throw new InvalidDataException("Stigma damage mismatch.");
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        if(_retainedStigma.Visible || _stigmaState.Visible)throw new InvalidDataException("Stigma control leaked outside World.");
        _disconnect.PerformClick(); await UntilAsync("Disconnected.");
        if(output is null)throw new InvalidOperationException();
        File.WriteAllText(output,JsonSerializer.Serialize(new {status="PASS",nativeWinForms=true,retainedStigma=true,monsterBefore=3,monsterAfter=1,damage=2,worldGate=true}));
        ProbeExitCode=0;
    }

    private async Task ProbeShieldAsync(string? output)
    {
        _login.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN") ?? throw new InvalidOperationException();
        _password.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
        _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
        _select.PerformClick(); await UntilAsync("Character selected.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if(!_retainedShield.Visible || !_retainedShield.Enabled || _shieldActive || _playerHp!=3 || _monster is not { } monster)
            throw new InvalidDataException("Retained Shield entry state invalid.");
        _retainedShield.PerformClick(); await UntilAsync("Retained Magic Shield applied.");
        if(!_shieldActive || _retainedShield.Enabled || _shieldState.Text!="Magic Shield: Active")
            throw new InvalidDataException("Shield activation not projected.");
        var queue=new Queue<(Point p,string[] steps)>();
        var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
        string[]? route=null;
        while(queue.TryDequeue(out var node))
        {
            if(Math.Abs(node.p.X-monster.Position.X)+Math.Abs(node.p.Y-monster.Position.Y)<=1){route=node.steps;break;}
            if(node.steps.Length>=8) continue;
            foreach(string direction in new[]{"north","south","east","west"})
            {
                Point next=CollisionView.Step(node.p,direction);
                if(_map.TileAt(next)=='.' && seen.Add(next))queue.Enqueue((next,[..node.steps,direction]));
            }
        }
        if(route is null)throw new InvalidDataException("No monster approach.");
        foreach(string direction in route){_moves[direction].PerformClick();await UntilAsync("Moved.");}
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(12));
        while(_shieldActive)
        {
            await CommandAsync("worldView",new {action="worldView"});
            await Task.Delay(100,deadline.Token);
        }
        if(_playerHp!=3 || _shieldState.Text!="Magic Shield: Inactive")throw new InvalidDataException("Shield absorption mismatch.");
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        if(_retainedShield.Visible || _shieldState.Visible)throw new InvalidDataException("Shield control leaked outside World.");
        _disconnect.PerformClick(); await UntilAsync("Disconnected.");
        if(output is null)throw new InvalidOperationException();
        File.WriteAllText(output,JsonSerializer.Serialize(new {status="PASS",nativeWinForms=true,retainedShield=true,health=3,absorbed=true,worldGate=true}));
        ProbeExitCode=0;
    }

    private async Task ProbeCureAsync(string? output)
    {
        _login.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN") ?? throw new InvalidOperationException();
        _password.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
        _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
        _select.PerformClick(); await UntilAsync("Character selected.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if(!_retainedCure.Visible || _retainedCure.Enabled || _playerHp!=_playerMaxHp || _monster is not { } monster)
            throw new InvalidDataException("Retained Cure entry state invalid.");
        var queue=new Queue<(Point p,string[] steps)>();
        var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
        string[]? route=null;
        while(queue.TryDequeue(out var node))
        {
            if(Math.Abs(node.p.X-monster.Position.X)+Math.Abs(node.p.Y-monster.Position.Y)<=1){route=node.steps;break;}
            if(node.steps.Length>=8) continue;
            foreach(string direction in new[]{"north","south","east","west"})
            {
                Point next=CollisionView.Step(node.p,direction);
                if(_map.TileAt(next)=='.' && seen.Add(next))queue.Enqueue((next,[..node.steps,direction]));
            }
        }
        if(route is null)throw new InvalidDataException("No monster approach.");
        foreach(string direction in route){_moves[direction].PerformClick();await UntilAsync("Moved.");}
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while(!_retainedCure.Enabled)
        {
            deadline.Token.ThrowIfCancellationRequested();
            if(_playerHp==0)throw new InvalidDataException("Defeated before Cure.");
            await CommandAsync("worldView",new {action="worldView"});
            await Task.Delay(100,deadline.Token);
        }
        int before=_playerHp!.Value;
        _retainedCure.PerformClick(); await UntilAsync("Retained Cure applied.");
        if(_playerHp!=before+1 || _playerHp>_playerMaxHp)
            throw new InvalidDataException("Authoritative healing mismatch.");
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        if(_retainedCure.Visible)throw new InvalidDataException("Cure control leaked outside World.");
        _disconnect.PerformClick(); await UntilAsync("Disconnected.");
        if(output is null)throw new InvalidOperationException();
        File.WriteAllText(output,JsonSerializer.Serialize(new {status="PASS",nativeWinForms=true,retainedCure=true,before,after=before+1,worldGate=true}));
        ProbeExitCode=0;
    }

    private async Task ProbeRebornAsync(string? output)
    {
        _login.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_LOGIN") ?? throw new InvalidOperationException();
        string password=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
        _password.Text=password; _connect.PerformClick();
        await UntilAsync("Connected to GMTest.");
        Guid id=_characterId ?? throw new InvalidDataException("Eligible fixture missing.");
        if(!_character.Text.Contains("WaterTaoist — Level 110",StringComparison.Ordinal))
            throw new InvalidDataException("Unexpected initial fixture.");
        _select.PerformClick(); await UntilAsync("Character selected.");
        bool npcMode=Environment.GetEnvironmentVariable("CQ_NATIVE_NPC_REBORN_PROBE")=="1";
        if(npcMode)
        {
            if(!_rebornNpcMode || _rebornPanel.Visible || _rebornExecute.Enabled)
                throw new InvalidDataException("NPC selection bypass.");
            _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
            if(!_rebornTalk.Enabled || _guidePosition is not Point guide)
                throw new InvalidDataException("Guide unavailable.");
            int Distance(Point p)=>Math.Abs(p.X-guide.X)+Math.Abs(p.Y-guide.Y);
            if(Distance(_map.Player)>1)
            {
                _rebornTalk.PerformClick(); await UntilAsync("NPC unavailable. Move next to a test NPC.");
                var queue=new Queue<(Point p,string[] steps)>();
                var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
                string[]? route=null;
                while(queue.TryDequeue(out var node))
                {
                    if(Distance(node.p)<=1){route=node.steps;break;}
                    if(node.steps.Length>=8) continue;
                    foreach(string direction in new[]{"north","south","east","west"})
                    {
                        Point next=CollisionView.Step(node.p,direction);
                        if(_map.TileAt(next)=='.' && seen.Add(next)) queue.Enqueue((next,[..node.steps,direction]));
                    }
                }
                if(route is null) throw new InvalidDataException("No guide approach.");
                foreach(string direction in route)
                { _moves[direction].PerformClick(); await UntilAsync("Moved."); }
            }
            _rebornTalk.PerformClick(); await UntilAsync("Test Guide dialogue opened.");
        }
        if(!_rebornPanel.Visible || !_rebornEligible || _rebornCount!=0 || _rebornClass.Items.Count!=6 || _rebornExecute.Enabled)
            throw new InvalidDataException("Eligibility/confirmation gate invalid.");
        _rebornClass.SelectedItem="Ninja";
        _rebornConfirm.Checked=true;
        if(!_rebornExecute.Enabled) throw new InvalidDataException("Confirmation unavailable.");
        _rebornExecute.PerformClick(); await UntilAsync("Test Reborn completed.");
        if(_characterId!=id || !_character.Text.Contains("Ninja — Level 15",StringComparison.Ordinal) ||
            _experience!=0 || (!npcMode && _rebornCount!=1) || _rebornEligible || _rebornExecute.Enabled || _rebornConfirm.Checked)
            throw new InvalidDataException("Authoritative reset mismatch.");
        if(npcMode && (_inWorld || _map.HasView || _rebornPanel.Visible || !_enter.Enabled))
            throw new InvalidDataException("NPC reset did not release world.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if((!npcMode && _rebornPanel.Visible) || _rebornExecute.Enabled) throw new InvalidDataException("Reborn unexpectedly enabled in world.");
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        if(npcMode ? _rebornPanel.Visible : !_rebornPanel.Visible || _rebornCount!=1)
            throw new InvalidDataException("Eligibility not refreshed.");
        _disconnect.PerformClick(); await UntilAsync("Disconnected.");
        if(_rebornPanel.Visible || _rebornCount.HasValue) throw new InvalidDataException("Reborn state leaked.");
        _password.Text=password; _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
        if(_characterId!=id || !_character.Text.Contains("Ninja — Level 15",StringComparison.Ordinal) || _experience!=0)
            throw new InvalidDataException("Reconnect state mismatch.");
        _select.PerformClick(); await UntilAsync("Character selected.");
        if((npcMode ? _rebornPanel.Visible : _rebornCount!=1) || _rebornEligible || _rebornExecute.Enabled) throw new InvalidDataException("Reconnect eligibility mismatch.");
        _disconnect.PerformClick(); await UntilAsync("Disconnected.");
        if(output is null) throw new InvalidOperationException();
        File.WriteAllText(output,JsonSerializer.Serialize(new {status="PASS",nativeWinForms=true,reborn=true,
            confirmed=true,level=15,experience=0,count=1,characterIdentityPreserved=true,worldGate=true,reconnect=true,npcMode}));
        ProbeExitCode=0;
    }

    private readonly List<int> _combatHp=new();
    private long _combatExperience,_combatSilver;

    private async Task ProbeCombatAsync(Guid character)
    {
        if(!_combatPanel.Visible || !_attack.Enabled || _monster is not { Health:3,MaxHealth:3 } target ||
            _experience!=0 || _silver!=0 || _ownedDrops.Count!=0) throw new InvalidDataException("Combat fixture not ready.");
        _combatHp.Add(target.Health);
        _attack.PerformClick();
        await UntilAsync("Monster unavailable. Move next to a living test monster.");
        if(_monster?.Health!=3 || _experience!=0 || _silver!=0) throw new InvalidDataException("Distant attack mutated state.");
        int Distance(Point p)=>Math.Abs(p.X-target.Position.X)+Math.Abs(p.Y-target.Position.Y);
        var queue=new Queue<(Point p,string[] steps)>();
        var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
        string[]? path=null;
        while(queue.TryDequeue(out var node))
        {
            if(Distance(node.p)<=1){path=node.steps;break;}
            if(node.steps.Length>=8) continue;
            foreach(string dir in new[]{"north","south","east","west"})
            {
                Point p=CollisionView.Step(node.p,dir);
                if(_map.TileAt(p)=='.' && seen.Add(p)) queue.Enqueue((p,[..node.steps,dir]));
            }
        }
        if(path is null || path.Length==0) throw new InvalidDataException("No combat approach.");
        foreach(string dir in path)
        {
            _status.Text="Approaching monster...";
            _moves[dir].PerformClick(); await UntilAsync("Moved.");
        }
        for(int hp=2;hp>=0;hp--)
        {
            _status.Text="Testing attack...";
            _attack.PerformClick();
            await UntilAsync(hp==0?"Test monster defeated.":"Test monster hit.");
            if(_monster?.Health!=hp) throw new InvalidDataException("Health mismatch.");
            if(hp>0 && (_experience!=0 || _silver!=0 || _ownedDrops.Count!=0)) throw new InvalidDataException("Early reward.");
            _combatHp.Add(hp);
        }
        if(_attack.Enabled || _experience!=7 || _silver!=11 || _lastDrop is not Guid item ||
           _ownedDrops.Count!=1 || !_ownedDrops.Contains(item)) throw new InvalidDataException("Kill reward mismatch.");
        _combatExperience=_experience; _combatSilver=_silver.Value;
        _refreshCombat.PerformClick(); await UntilAsync("Combat refreshed.");
        if(_attack.Enabled || _monster?.Health!=0 || _experience!=7 || _silver!=11 || !_ownedDrops.Contains(item))
            throw new InvalidDataException("Reward readback mismatch.");
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if(_characterId!=character || _experience!=7 || _silver!=11 || !_ownedDrops.Contains(item) ||
            _ownedDrops.Count!=1 || _monster?.Health!=0 || _attack.Enabled)
            throw new InvalidDataException("Reward re-entry mismatch.");
    }

    private async Task ProbePickupAsync(Guid character)
    {
        if(!_itemsPanel.Visible || !_pickup.Enabled || _inventoryCapacity!=1 || _inventoryList.Items.Count!=0 ||
            _groundChoice.SelectedItem is not GroundChoice item || _ownedDrops.Count!=1)
            throw new InvalidDataException("Pickup fixture not ready.");
        int Distance(Point p)=>Math.Abs(p.X-item.X)+Math.Abs(p.Y-item.Y);
        if(Distance(_map.Player)<=1) throw new InvalidDataException("Expected distant pickup.");
        _pickup.PerformClick();
        await UntilAsync("Item unavailable, out of reach, or inventory full.");
        if(!_ownedDrops.Contains(item.Id) || _inventoryList.Items.Count!=0) throw new InvalidDataException("Distant pickup mutated state.");
        var queue=new Queue<(Point p,string[] steps)>();
        var seen=new HashSet<Point>{_map.Player}; queue.Enqueue((_map.Player,[]));
        string[]? path=null;
        while(queue.TryDequeue(out var node))
        {
            if(Distance(node.p)<=1){path=node.steps;break;}
            if(node.steps.Length>=8) continue;
            foreach(string dir in new[]{"north","south","east","west"})
            {
                Point p=CollisionView.Step(node.p,dir);
                if(_map.TileAt(p)=='.' && seen.Add(p)) queue.Enqueue((p,[..node.steps,dir]));
            }
        }
        if(path is null || path.Length==0) throw new InvalidDataException("No pickup approach.");
        foreach(string dir in path)
        {
            _status.Text="Approaching item...";
            _moves[dir].PerformClick(); await UntilAsync("Moved.");
        }
        if(!_pickup.Enabled || (_groundChoice.SelectedItem as GroundChoice)?.Id!=item.Id) throw new InvalidDataException("Item missing.");
        _pickup.PerformClick(); await UntilAsync("Item picked up.");
        InventoryEntry Check()
        {
            if(_ownedDrops.Count!=0 || _groundChoice.Items.Count!=0 || _pickup.Enabled ||
               _inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry entry ||
               entry.Id!=item.Id || entry.Slot!=0 || _experience!=7 || _silver!=11)
                throw new InvalidDataException("Pickup exclusivity mismatch.");
            return entry;
        }
        var before=Check();
        // The existing owner returns the same receipt on an already-picked item.
        _status.Text="Testing pickup replay...";
        await CommandAsync("pickupItem",new {action="pickupItem",itemId=item.Id});
        await UntilAsync("Item picked up.");
        if(Check()!=before) throw new InvalidDataException("Replay mutated inventory.");
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        if(_inventoryList.Items.Count!=0 || _itemsPanel.Visible) throw new InvalidDataException("Inventory leaked after leave.");
        _disconnect.PerformClick(); await UntilAsync("Disconnected.");
        _password.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
        _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
        if(_characterId!=character) throw new InvalidDataException("Reconnect identity mismatch.");
        _select.PerformClick(); await UntilAsync("Character selected.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if(Check()!=before) throw new InvalidDataException("Inventory not durable.");
        _refreshItems.PerformClick(); await UntilAsync("Items refreshed.");
        if(Check()!=before) throw new InvalidDataException("Refresh mismatch.");
    }

    private readonly List<long> _equipmentRevisions=new();

    private async Task ProbeEquipmentAsync(Guid character)
    {
        if(!_equipmentAvailable || !_equipmentPanel.Visible || !_equip.Enabled || _unequip.Enabled ||
            _inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry original ||
            _equipmentList.Items.Count!=0) throw new InvalidDataException("Equipment fixture not ready.");
        _equipmentRevisions.Add(original.Revision);
        async Task Reconnect()
        {
            _leave.PerformClick(); await UntilAsync("Left GMTest world.");
            if(_equipmentPanel.Visible || _equip.Enabled || _unequip.Enabled || _equipmentList.Items.Count!=0)
                throw new InvalidDataException("Equipment leaked after leave.");
            _disconnect.PerformClick(); await UntilAsync("Disconnected.");
            _password.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
            _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
            if(_characterId!=character) throw new InvalidDataException("Reconnect identity mismatch.");
            _select.PerformClick(); await UntilAsync("Character selected.");
            _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        }
        EquippedEntry CheckEquipped()
        {
            if(_inventoryList.Items.Count!=0 || _ownedDrops.Count!=0 || _equip.Enabled || !_unequip.Enabled ||
                _equipmentList.Items.Count!=1 || _equipmentList.Items[0] is not EquippedEntry equipped ||
                equipped.Id!=original.Id || equipped.Slot!="TestAccessory" || equipped.Revision!=original.Revision+1 ||
                _experience!=7 || _silver!=11) throw new InvalidDataException("Equipped identity/revision mismatch.");
            return equipped;
        }
        _equip.PerformClick(); await UntilAsync("Item equipped.");
        var equipped=CheckEquipped(); _equipmentRevisions.Add(equipped.Revision);
        await CommandAsync("unequipItem",new {action="unequipItem",itemId=original.Id,revision=original.Revision});
        await UntilAsync("Equipment move denied.");
        if(CheckEquipped()!=equipped) throw new InvalidDataException("Stale revision mutated equipment.");
        await Reconnect();
        if(CheckEquipped()!=equipped) throw new InvalidDataException("Equipment not durable.");
        _unequip.PerformClick(); await UntilAsync("Item unequipped.");
        InventoryEntry CheckUnequipped()
        {
            if(_equipmentList.Items.Count!=0 || _ownedDrops.Count!=0 || _unequip.Enabled || !_equip.Enabled ||
                _inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry item ||
                item.Id!=original.Id || item.Slot!=original.Slot || item.Revision!=original.Revision+2 ||
                _experience!=7 || _silver!=11) throw new InvalidDataException("Unequip identity/revision mismatch.");
            return item;
        }
        var returned=CheckUnequipped(); _equipmentRevisions.Add(returned.Revision);
        await Reconnect();
        if(CheckUnequipped()!=returned) throw new InvalidDataException("Unequip not durable.");
    }

    private readonly List<long> _warehouseRevisions=new();

    private async Task ProbeWarehouseAsync(Guid character)
    {
        if(!_warehouseAvailable || !_warehousePanel.Visible || !_deposit.Enabled || _withdraw.Enabled ||
           _guidePosition is not Point guide || _inventoryList.Items.Count!=1 ||
           _inventoryList.Items[0] is not InventoryEntry original || _warehouseList.Items.Count!=0)
            throw new InvalidDataException("Warehouse fixture not ready.");
        _warehouseRevisions.Add(original.Revision);
        int Distance(Point p)=>Math.Abs(p.X-guide.X)+Math.Abs(p.Y-guide.Y);
        if(Distance(_map.Player)<=1) throw new InvalidDataException("Expected distant guide.");
        string[] Approach()
        {
            var q=new Queue<(Point p,string[] steps)>();
            var seen=new HashSet<Point>{_map.Player}; q.Enqueue((_map.Player,[]));
            while(q.TryDequeue(out var node))
            {
                if(Distance(node.p)<=1) return node.steps;
                if(node.steps.Length>=8) continue;
                foreach(string dir in new[]{"north","south","east","west"})
                {
                    Point p=CollisionView.Step(node.p,dir);
                    if(_map.TileAt(p)=='.' && seen.Add(p)) q.Enqueue((p,[..node.steps,dir]));
                }
            }
            throw new InvalidDataException("No guide approach.");
        }
        async Task WalkToGuide()
        {
            foreach(string dir in Approach())
            {
                _status.Text="Approaching guide...";
                _moves[dir].PerformClick(); await UntilAsync("Moved.");
            }
        }
        InventoryEntry CheckInventory(long revision)
        {
            if(_warehouseList.Items.Count!=0 || _equipmentList.Items.Count!=0 || _ownedDrops.Count!=0 ||
               _inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry item ||
               item.Id!=original.Id || item.Slot!=original.Slot || item.Revision!=revision ||
               _experience!=7 || _silver!=11 || !_deposit.Enabled || _withdraw.Enabled)
                throw new InvalidDataException("Warehouse inventory mismatch.");
            return item;
        }
        WarehouseEntry CheckStored()
        {
            if(_inventoryList.Items.Count!=0 || _equipmentList.Items.Count!=0 || _ownedDrops.Count!=0 ||
               _warehouseList.Items.Count!=1 || _warehouseList.Items[0] is not WarehouseEntry item ||
               item.Id!=original.Id || item.Slot!=0 || item.Revision!=original.Revision+1 ||
               _experience!=7 || _silver!=11 || _deposit.Enabled || !_withdraw.Enabled)
                throw new InvalidDataException("Warehouse stored identity mismatch.");
            return item;
        }
        async Task Reconnect()
        {
            _leave.PerformClick(); await UntilAsync("Left GMTest world.");
            if(_warehousePanel.Visible || _warehouseList.Items.Count!=0 || _deposit.Enabled || _withdraw.Enabled)
                throw new InvalidDataException("Warehouse leaked after leave.");
            _disconnect.PerformClick(); await UntilAsync("Disconnected.");
            _password.Text=Environment.GetEnvironmentVariable("CQ_NATIVE_PROBE_PASSWORD") ?? throw new InvalidOperationException();
            _connect.PerformClick(); await UntilAsync("Connected to GMTest.");
            if(_characterId!=character) throw new InvalidDataException("Reconnect identity mismatch.");
            _select.PerformClick(); await UntilAsync("Character selected.");
            _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        }
        _deposit.PerformClick(); await UntilAsync("Warehouse move denied.");
        if(CheckInventory(original.Revision)!=original) throw new InvalidDataException("Distant deposit mutated item.");
        await WalkToGuide();
        _deposit.PerformClick(); await UntilAsync("Item deposited.");
        var stored=CheckStored(); _warehouseRevisions.Add(stored.Revision);
        await CommandAsync("withdrawWarehouse",new {action="withdrawWarehouse",itemId=stored.Id,revision=original.Revision});
        await UntilAsync("Warehouse move denied.");
        if(CheckStored()!=stored) throw new InvalidDataException("Stale withdraw mutated item.");
        await Reconnect();
        if(CheckStored()!=stored || Distance(_map.Player)<=1) throw new InvalidDataException("Warehouse not durable.");
        _withdraw.PerformClick(); await UntilAsync("Warehouse move denied.");
        if(CheckStored()!=stored) throw new InvalidDataException("Distant withdraw mutated item.");
        await WalkToGuide();
        _withdraw.PerformClick(); await UntilAsync("Item withdrawn.");
        var returned=CheckInventory(original.Revision+2); _warehouseRevisions.Add(returned.Revision);
        await Reconnect();
        if(CheckInventory(original.Revision+2)!=returned) throw new InvalidDataException("Withdraw not durable.");
    }

    private readonly List<long> _shopSilver=new();
    private async Task ProbeTradeAndShopAsync(Guid character)
    {
        if(!_tradeAvailable || !_shopPanel.Visible || _buyPrice!=5 || _sellPrice!=2 ||
            _inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry original ||
            _silver!=11) throw new InvalidDataException("Trade/shop fixture not ready.");
        using var peer=new LoginForm(_origin.Port,false);
        peer.Show(this);
        string login=Environment.GetEnvironmentVariable("CQ_NATIVE_PEER_LOGIN") ?? throw new InvalidOperationException();
        string password=Environment.GetEnvironmentVariable("CQ_NATIVE_PEER_PASSWORD") ?? throw new InvalidOperationException();
        async Task ConnectPeer()
        {
            peer._login.Text=login; peer._password.Text=password;
            peer._connect.PerformClick(); await peer.UntilAsync("Connected to GMTest.");
        }
        async Task Refresh(LoginForm form)
        {
            form._status.Text="Refreshing...";
            form._refreshCombat.PerformClick(); await form.UntilAsync("Combat refreshed.");
        }
        await ConnectPeer();
        peer._name.Text="P"+Guid.NewGuid().ToString("N")[..12];
        peer._class.SelectedItem="Warrior";
        peer._create.PerformClick(); await peer.UntilAsync("Character created.");
        Guid peerId=peer._characterId ?? throw new InvalidOperationException();
        peer._select.PerformClick(); await peer.UntilAsync("Character selected.");
        peer._enter.PerformClick(); await peer.UntilAsync("Entered GMTest world.");
        await Refresh(this);
        if(!_offer.Enabled || (_tradePeers.SelectedItem as TradePeer)?.Id!=peerId) throw new InvalidDataException("Peer unavailable.");
        _offer.PerformClick(); await UntilAsync("Trade offered.");
        if(_offers.SelectedItem is not TradeOffer first || first.ItemId!=original.Id || _inventoryList.Items.Count!=1) throw new InvalidDataException("Offer mismatch.");
        await Refresh(peer);
        if(!peer._accept.Enabled || (peer._offers.SelectedItem as TradeOffer)?.Id!=first.Id) throw new InvalidDataException("Incoming offer mismatch.");
        _cancel.PerformClick(); await UntilAsync("Trade cancelled.");
        await Refresh(peer);
        if(peer._offers.Items.Count!=0 || _offers.Items.Count!=0 || _inventoryList.Items.Count!=1) throw new InvalidDataException("Cancel mismatch.");
        _offer.PerformClick(); await UntilAsync("Trade offered.");
        if(_offers.SelectedItem is not TradeOffer second || second.Id==first.Id) throw new InvalidDataException("Offer identity mismatch.");
        await Refresh(peer);
        peer._accept.PerformClick(); await peer.UntilAsync("Trade accepted.");
        await Refresh(this);
        if(_inventoryList.Items.Count!=0 || _offers.Items.Count!=0 || peer._inventoryList.Items.Count!=1 ||
           peer._inventoryList.Items[0] is not InventoryEntry received || received.Id!=original.Id ||
           received.Revision!=original.Revision+1 || peer._offers.Items.Count!=0) throw new InvalidDataException("Trade ownership mismatch.");
        peer._leave.PerformClick(); await peer.UntilAsync("Left GMTest world.");
        peer._disconnect.PerformClick(); await peer.UntilAsync("Disconnected.");
        await ConnectPeer();
        if(peer._characterId!=peerId) throw new InvalidDataException("Peer identity mismatch.");
        peer._select.PerformClick(); await peer.UntilAsync("Character selected.");
        peer._enter.PerformClick(); await peer.UntilAsync("Entered GMTest world.");
        if(peer._inventoryList.Items.Count!=1 || !Equals(peer._inventoryList.Items[0],received)) throw new InvalidDataException("Trade not durable.");
        peer._leave.PerformClick(); await peer.UntilAsync("Left GMTest world.");
        peer._disconnect.PerformClick(); await peer.UntilAsync("Disconnected.");
        peer.Close();
        _shopSilver.Add(_silver!.Value);
        _buy.PerformClick(); await UntilAsync("Shop request denied.");
        if(_silver!=11 || _inventoryList.Items.Count!=0 || _guidePosition is not Point guide) throw new InvalidDataException("Far shop mutated state.");
        var q=new Queue<(Point p,string[] steps)>(); var seen=new HashSet<Point>{_map.Player}; q.Enqueue((_map.Player,[]));
        string[]? approach=null;
        while(q.TryDequeue(out var node))
        {
            if(Math.Abs(node.p.X-guide.X)+Math.Abs(node.p.Y-guide.Y)<=1){approach=node.steps;break;}
            if(node.steps.Length>=8) continue;
            foreach(string dir in new[]{"north","south","east","west"})
            {
                Point p=CollisionView.Step(node.p,dir);
                if(_map.TileAt(p)=='.' && seen.Add(p)) q.Enqueue((p,[..node.steps,dir]));
            }
        }
        if(approach is null || approach.Length==0) throw new InvalidDataException("Shop approach missing.");
        foreach(string dir in approach){_status.Text="Approaching shop...";_moves[dir].PerformClick();await UntilAsync("Moved.");}
        _buy.PerformClick(); await UntilAsync("Item purchased.");
        if(_silver!=6 || _inventoryList.Items.Count!=1 || _inventoryList.Items[0] is not InventoryEntry purchased ||
           purchased.Id!=_shopItem || purchased.Id==original.Id) throw new InvalidDataException("Purchase mismatch.");
        _shopSilver.Add(_silver.Value);
        _buy.PerformClick(); await UntilAsync("Shop request denied.");
        if(_silver!=6 || _inventoryList.Items.Count!=1 || !Equals(_inventoryList.Items[0],purchased)) throw new InvalidDataException("Full inventory charged.");
        _sell.PerformClick(); await UntilAsync("Item sold.");
        if(_silver!=8 || _shopItem!=purchased.Id || _inventoryList.Items.Count!=0 || _ownedDrops.Count!=0) throw new InvalidDataException("Sale mismatch.");
        _shopSilver.Add(_silver.Value);
        _leave.PerformClick(); await UntilAsync("Left GMTest world.");
        if(_tradePanel.Visible || _shopPanel.Visible || _offers.Items.Count!=0) throw new InvalidDataException("Trade/shop state leaked.");
        _enter.PerformClick(); await UntilAsync("Entered GMTest world.");
        if(_characterId!=character || _silver!=8 || _inventoryList.Items.Count!=0 || _ownedDrops.Count!=0) throw new InvalidDataException("Sale not durable.");
    }

    private uint _probeMapId;
    private int _probeSteps;
    private bool _probeBlocked;

    private Point _terrainBefore, _terrainAfter;
    private int _walkFrames;
    private bool _probeJumpBlocked;
    private int _jumpFrames;

    private async Task ProbeJumpAsync(string? output)
    {
        if(!_jumpEnabled || !_jump.Enabled || !_jumpPanel.Visible || _map.MapId!=1002 || !_terrain.HasJump)
            throw new InvalidDataException("Physical test jump fixture required.");
        var start=_map.Player;
        var target=new Point(start.X+2,start.Y);
        int starts=_terrain.WalkStarts, jumpStarts=_terrain.JumpStarts;
        async Task Request(Point p,string expected)
        {
            _jumpX.Value=p.X; _jumpY.Value=p.Y;
            _status.Text="Testing jump...";
            _jump.PerformClick();
            await UntilAsync(expected);
        }
        await Request(new Point(start.X+20,start.Y),"Test jump unavailable or blocked.");
        if(_map.Player!=start || _terrain.JumpStarts!=jumpStarts) throw new InvalidDataException("Range denial changed position.");
        await Request(target,"Test jump accepted.");
        if(_map.Player!=target || _terrain.SpriteAnchor!=TerrainView.Project(target) ||
            _terrain.WalkStarts!=starts || _terrain.WalkFrame!=-1 ||
            _terrain.JumpStarts!=jumpStarts+1 || _terrain.JumpFrame<0) throw new InvalidDataException("Jump animation not started.");
        await Request(start,"Test jump unavailable or blocked.");
        if(_map.Player!=target || _terrain.JumpStarts!=jumpStarts+1) throw new InvalidDataException("Cooldown denial changed position.");
        var hashes=new HashSet<string>();
        var frames=new HashSet<int>();
        using(var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(3)))
        {
            do
            {
                int frame=_terrain.JumpFrame;
                if(frame>=0 && frames.Add(frame))
                {
                    using var bitmap=CaptureTerrain();
                    using var memory=new MemoryStream();
                    bitmap.Save(memory,System.Drawing.Imaging.ImageFormat.Png);
                    hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memory.ToArray())));
                    if(output is not null && frames.Count<=4) bitmap.Save(output+".jump-"+frame+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
                await Task.Delay(15,deadline.Token);
            } while(_terrain.JumpFrame>=0);
        }
        _jumpFrames=hashes.Count;
        if(_jumpFrames<2 || _terrain.VisualAnchor!=TerrainView.Project(target) || _terrain.JumpFrame!=-1)
            throw new InvalidDataException("Jump render or final landing mismatch.");
        await Task.Delay(1600);
        await Request(start,"Test jump accepted.");
        if(_map.Player!=start || _terrain.JumpStarts!=jumpStarts+2) throw new InvalidDataException("Return jump mismatch.");
        // Leave while the animation is active, then enter the same session again.
        _leave.PerformClick();
        await UntilAsync("Left GMTest world.");
        if(_terrain.JumpFrame!=-1 || _terrain.CanPresent) throw new InvalidDataException("Jump not cleared on leave.");
        _enter.PerformClick();
        await UntilAsync("Entered GMTest world.");
        if(_map.Player!=start || _terrain.JumpFrame!=-1) throw new InvalidDataException("Jump restarted on entry.");
        await Task.Delay(1600);
    }

    private async Task ProbeTerrainAndMovementAsync(string? output)
    {
        if (!_terrain.CanPresent || !_terrain.Visible) throw new InvalidDataException("Verified terrain and character required.");
        _terrainBefore = _terrain.SpriteAnchor;
        using var first = CaptureTerrain();
        if (!_terrain.HasWalk || _terrain.WalkFrame != -1) throw new InvalidDataException("Verified walk atlas required.");
        await ProbeMovementAsync(output);
        _collisionOnly.Checked = false;
        _terrainAfter = _terrain.SpriteAnchor;
        if (!_terrain.Visible || _terrainAfter == _terrainBefore || _terrainAfter != TerrainView.Project(_map.Player))
            throw new InvalidDataException("Terrain position mismatch.");
        using var second = CaptureTerrain();
        int changed = 0;
        for(int y=0;y<second.Height;y++) for(int x=0;x<second.Width;x++)
            if(first.GetPixel(x,y).ToArgb()!=second.GetPixel(x,y).ToArgb()) changed++;
        if (changed < 100) throw new InvalidDataException("Terrain frame did not change.");
        if (output is not null)
        {
            first.Save(output + ".terrain-before.png", System.Drawing.Imaging.ImageFormat.Png);
            second.Save(output + ".terrain-after.png", System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    private Bitmap CaptureTerrain()
    {
        var bitmap = new Bitmap(_terrain.Width, _terrain.Height);
        _terrain.DrawToBitmap(bitmap, _terrain.ClientRectangle);
        if (!_terrain.VerifyComposition(bitmap))
        {
            bitmap.Dispose();
            throw new InvalidDataException("Terrain or character pixel mismatch.");
        }
        return bitmap;
    }

    private async Task ProbeMovementAsync(string? output)
    {
        if (_map.MapId != 1002 || !_map.HasView || !_movementEnabled) throw new InvalidDataException("Physical Twin City required.");
        _probeMapId = _map.MapId;
        var start = _map.Player;
        string[] path = _map.PathToBlockedNeighbor();
        if (path.Length < 2 || path.Length > 40) throw new InvalidDataException("No bounded path to a blocked tile.");
        foreach (string direction in path[..^1])
        {
            Point expected = CollisionView.Step(_map.Player, direction);
            _status.Text = "Testing movement...";
            _moves[direction].PerformClick();
            await UntilAsync("Moved.");
            if (_map.Player != expected) throw new InvalidDataException("Movement coordinate mismatch.");
            _probeSteps++;
            await ProbeWalkFramesAsync(output, _probeSteps == 1);
        }
        var before = _map.Player;
        string denied = path[^1];
        if (_map.TileAt(CollisionView.Step(before, denied)) != '#') throw new InvalidDataException("Blocked tile missing.");
        Point visualBefore = _terrain.VisualAnchor;
        int startsBefore = _terrain.WalkStarts;
        _status.Text = "Testing collision...";
        _moves[denied].PerformClick();
        await UntilAsync("Movement unavailable or blocked.");
        if (_map.Player != before || _probeSteps == 0 || before == start) throw new InvalidDataException("Collision state mismatch.");
        if (_terrain.WalkStarts != startsBefore || _terrain.WalkFrame != -1 || _terrain.VisualAnchor != visualBefore)
            throw new InvalidDataException("Denied step started walk.");
        int jumpStartsBefore=_terrain.JumpStarts;
        _jumpX.Value=CollisionView.Step(before,denied).X;
        _jumpY.Value=CollisionView.Step(before,denied).Y;
        _status.Text="Testing blocked jump...";
        _jump.PerformClick();
        await UntilAsync("Test jump unavailable or blocked.");
        if(_map.Player!=before || _terrain.VisualAnchor!=visualBefore || _terrain.JumpStarts!=jumpStartsBefore || _terrain.JumpFrame!=-1) throw new InvalidDataException("Blocked jump moved.");
        _probeJumpBlocked=true;
        _probeBlocked = true;
        _collisionOnly.Checked = true;
        using var bitmap = new Bitmap(_map.Width, _map.Height);
        _map.DrawToBitmap(bitmap, _map.ClientRectangle);
        Point center = _map.CellCenter(before);
        Point blocked = _map.CellCenter(CollisionView.Step(before, denied));
        if (bitmap.GetPixel(center.X, center.Y).ToArgb() != CollisionView.PlayerColor.ToArgb() ||
            bitmap.GetPixel(blocked.X, blocked.Y).ToArgb() != CollisionView.BlockedColor.ToArgb())
            throw new InvalidDataException("Rendered marker or blocked tile mismatch.");
        if (output is not null) bitmap.Save(output + ".png", System.Drawing.Imaging.ImageFormat.Png);
    }

    private async Task ProbeWalkFramesAsync(string? output, bool capture)
    {
        var frames = new HashSet<int>();
        var hashes = new HashSet<string>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        do
        {
            int frame = _terrain.WalkFrame;
            if (frame >= 0 && frames.Add(frame) && capture)
            {
                using var bitmap = CaptureTerrain();
                using var memory = new MemoryStream();
                bitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memory.ToArray())));
                if (output is not null && frames.Count <= 4) bitmap.Save(output + ".walk-" + frame + ".png", System.Drawing.Imaging.ImageFormat.Png);
            }
            await Task.Delay(15, deadline.Token);
        } while (_terrain.WalkFrame >= 0);
        if (frames.Count < 2 || _terrain.VisualAnchor != _terrain.SpriteAnchor ||
            (capture && hashes.Count < 2)) throw new InvalidDataException("Walk frames or final anchor not confirmed.");
        if (capture) _walkFrames = hashes.Count;
    }

    private async Task UntilAsync(string expected)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (_status.Text != expected) await Task.Delay(40, deadline.Token);
    }

    private static string? Status(JsonDocument document) => document.RootElement.GetProperty("status").GetString();
    private static async Task SendAsync(ClientWebSocket socket, object message, CancellationToken token)
        => await socket.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(message)),
            WebSocketMessageType.Text, true, token);

    private static async Task<JsonDocument> ReceiveAsync(ClientWebSocket socket, CancellationToken token)
    {
        using var data = new MemoryStream();
        byte[] buffer = new byte[4096];
        while (true)
        {
            var chunk = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            if (chunk.MessageType != WebSocketMessageType.Text || data.Length + chunk.Count > 16384)
                throw new InvalidDataException("Unexpected response.");
            data.Write(buffer, 0, chunk.Count);
            if (chunk.EndOfMessage) return JsonDocument.Parse(data.ToArray());
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        StopRoute();
        _peerRefresh.Stop(); _peerRefresh.Dispose();
        _lifetime.Cancel(); _socket?.Dispose(); _http.Dispose();
        base.OnFormClosing(e);
    }
}

internal sealed class CollisionView : WalkInputView
{
    private string[] _rows = [];
    private Point _origin;
    private Point[] _peers = [];
    private Point? _portal;
    public string PortalHint { get; private set; } = "";
    public Point Player { get; private set; }
    public uint MapId { get; private set; }
    public bool HasView => _rows.Length == 21;
    public IReadOnlyList<Point> PeerPositions => _peers;
    public static readonly Color PlayerColor = Color.FromArgb(248, 200, 106);
    public static readonly Color BlockedColor = Color.FromArgb(85, 67, 84);
    private static readonly string[] Directions = ["north", "south", "west", "east"];
    public CollisionView() { DoubleBuffered = true; BackColor = Color.FromArgb(17, 24, 39); }
    public void Clear() { _rows = []; _peers = []; _portal=null; PortalHint=""; MapId = 0; Invalidate(); }
    public void SetViewport(JsonElement view, int x, int y, uint mapId)
    {
        if (view.ValueKind == JsonValueKind.Null) { Clear(); return; }
        if (view.GetProperty("size").GetInt32() != 21) throw new InvalidDataException("Invalid viewport.");
        var rows = view.GetProperty("rows").EnumerateArray().Select(r => r.GetString() ?? "").ToArray();
        if (rows.Length != 21 || rows.Any(r => r.Length != 21 || r.Any(c => c is not ('.' or '#' or ' '))))
            throw new InvalidDataException("Invalid collision rows.");
        var origin = new Point(view.GetProperty("originX").GetInt32(), view.GetProperty("originY").GetInt32());
        int px = x - origin.X, py = y - origin.Y;
        if (px is < 0 or >= 21 || py is < 0 or >= 21 || rows[py][px] != '.')
            throw new InvalidDataException("Invalid player position.");
        _rows = rows; _origin = origin; Player = new Point(x,y); MapId = mapId;
        _portal=null; PortalHint="";
        if(view.TryGetProperty("portal",out var portal) && portal.ValueKind==JsonValueKind.Object)
        {
            var tile=new Point(portal.GetProperty("x").GetInt32(),portal.GetProperty("y").GetInt32());
            if(TileAt(tile)=='.') { _portal=tile; PortalHint=" | Walk onto the outlined portal to "+portal.GetProperty("destinationScene").GetString()+"."; }
        }
        _peers = view.GetProperty("peers").EnumerateArray().Take(16)
            .Select(p => new Point(p.GetProperty("x").GetInt32(),p.GetProperty("y").GetInt32())).ToArray();
        Invalidate();
    }
    public char TileAt(Point p)
    {
        int x=p.X-_origin.X,y=p.Y-_origin.Y;
        return HasView && x is >=0 and <21 && y is >=0 and <21 ? _rows[y][x] : ' ';
    }
    public static Point Step(Point p,string d) => d switch
    {
        "north" => new(p.X,p.Y-1), "south" => new(p.X,p.Y+1), "west" => new(p.X-1,p.Y),
        "east" => new(p.X+1,p.Y), _ => throw new ArgumentException("Invalid direction.")
    };
    public string[] PathToBlockedNeighbor()
    {
        var queue = new Queue<(Point Position, string[] Path)>();
        var seen = new HashSet<Point> { Player };
        queue.Enqueue((Player, []));
        while(queue.TryDequeue(out var node))
        {
            foreach(string d in Directions)
            {
                Point target=Step(node.Position,d);
                char tile=TileAt(target);
                if(tile=='#' && node.Path.Length>0) return [..node.Path,d];
                if(tile=='.' && seen.Add(target)) queue.Enqueue((target,[..node.Path,d]));
            }
        }
        return [];
    }
    private int Cell => Math.Min(ClientSize.Width,ClientSize.Height)/21;
    public Point? PickTile(Point click, bool terrain, Func<Point,Point>? projection=null,int scale=1)
    {
        if (!HasView) return null;
        for (int y=0;y<21;y++) for (int x=0;x<21;x++)
        {
            Point tile=new(_origin.X+x,_origin.Y+y);
            if (TileAt(tile)==' ') continue;
            Point center=terrain?(projection??TerrainView.Project)(tile):CellCenter(tile);
            bool hit=terrain?Math.Abs(click.X-center.X)*8+Math.Abs(click.Y-center.Y)*16<128*scale
                :Math.Abs(click.X-center.X)<Cell/2 && Math.Abs(click.Y-center.Y)<Cell/2;
            if(hit) return tile;
        }
        return null;
    }
    public Point CellCenter(Point p) => new((p.X-_origin.X)*Cell+Cell/2,(p.Y-_origin.Y)*Cell+Cell/2);
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(!HasView || Cell<2) return;
        using var open = new SolidBrush(Color.FromArgb(72,97,78));
        using var blocked = new SolidBrush(BlockedColor);
        using var player = new SolidBrush(PlayerColor);
        using var peer = new Pen(Color.FromArgb(112,191,255),2);
        for(int y=0;y<21;y++) for(int x=0;x<21;x++)
            if(_rows[y][x]!=' ') e.Graphics.FillRectangle(_rows[y][x]=='.'?open:blocked,x*Cell,y*Cell,Cell-1,Cell-1);
        if(_portal is Point portalTile)
        {
            using var outline=new Pen(Color.FromArgb(229,182,255),3);
            Point c=CellCenter(portalTile);
            e.Graphics.DrawRectangle(outline,c.X-Cell/2+2,c.Y-Cell/2+2,Cell-5,Cell-5);
        }
        foreach(Point p in _peers)
        {
            if(TileAt(p)!='.') continue;
            Point c=CellCenter(p);
            e.Graphics.DrawEllipse(peer,c.X-Cell/2+2,c.Y-Cell/2+2,Cell-4,Cell-4);
        }
        Point center=CellCenter(Player);
        e.Graphics.FillEllipse(player,center.X-Cell/3,center.Y-Cell/3,Cell*2/3,Cell*2/3);
    }
}

internal sealed class TerrainView : WalkInputView
{
    private Bitmap? _terrain, _character, _walk, _jumpAtlas, _expandedTerrain;
    private bool _followCamera;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool FollowCamera { get => _followCamera; set { _followCamera=value; Invalidate(); } }
    public int CameraScale => FollowCamera?2:1;
    // View the existing verified crop at native resolution; never invent terrain outside it.
    public static Point ClampCamera(Point projected) => new(Math.Clamp(projected.X*2-384,0,768),Math.Clamp(projected.Y*2-256,0,512));
    public bool HasExpandedTerrain => _expandedTerrain is not null;
    private bool ExpandedView => FollowCamera && HasExpandedTerrain;
    private Point CropOffset => ExpandedView?new Point(512,512):Point.Empty;
    public Point CameraOrigin
    {
        get
        {
            if(!FollowCamera || !_position.HasValue) return Point.Empty;
            Point p=VisualAnchor;
            if(!ExpandedView) return ClampCamera(p);
            return new(Math.Clamp(p.X*2+512-384,0,2560-768),Math.Clamp(p.Y*2+512-256,0,2048-512));
        }
    }
    public bool ShowsBeyondBase => ExpandedView && (CameraOrigin.X<512 || CameraOrigin.Y<512 ||
        CameraOrigin.X+768>512+1536 || CameraOrigin.Y+512>512+1024);
    private Point ToScreen(Point p) { Point origin=CameraOrigin,offset=CropOffset; return new(p.X*CameraScale+offset.X-origin.X,p.Y*CameraScale+offset.Y-origin.Y); }
    public void SetExpandedTerrain(Bitmap terrain) { _expandedTerrain?.Dispose(); _expandedTerrain=terrain; Invalidate(); }
    public Point ScreenProject(Point tile) => ToScreen(Project(tile));
    public Point ScreenVisualAnchor => ToScreen(VisualAnchor);
    private readonly System.Windows.Forms.Timer _walkTimer = new() { Interval = 15 };
    private Point _from;
    private long _walkStart;
    private double _progress = 1;
    private const double PreviewMs = 500; // Presentation only, not gameplay speed.
    private Point? _position;
    private Point[] _peers = [];
    public void SetPeers(IReadOnlyList<Point> peers) { _peers = peers.Take(16).ToArray(); Invalidate(); }
    public Point SpriteAnchor => _position is Point p ? Project(p) : Point.Empty;
    private bool FitsBase(Point p) => p.X is >=32 and <736 && p.Y is >=80 and <512;
    private bool FitsView(Point p) => ExpandedView
        ? p.X*2+512 is >=64 and <2496 && p.Y*2+512 is >=160 and <2048
        : FitsBase(p);
    public bool CanPresent => _terrain is not null && _character is not null &&
        _position.HasValue && FitsView(SpriteAnchor);

    public bool HasWalk => _walk is not null;
    public int WalkFrame { get; private set; } = -1;
    public int WalkStarts { get; private set; }
    public bool HasJump => _jumpAtlas is not null;
    public int JumpFrame { get; private set; } = -1;
    public int JumpStarts { get; private set; }
    public Point VisualAnchor => WalkFrame < 0 && JumpFrame < 0 ? SpriteAnchor :
        new((int)Math.Round(_from.X+(SpriteAnchor.X-_from.X)*_progress),
            (int)Math.Round(_from.Y+(SpriteAnchor.Y-_from.Y)*_progress));

    public TerrainView()
    {
        DoubleBuffered = true; BackColor = Color.FromArgb(17,24,39);
        _walkTimer.Tick += (_, _) =>
        {
            _progress = Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(_walkStart).TotalMilliseconds/PreviewMs,0,1);
            if (_progress >= 1) StopWalk();
            else { if(JumpFrame>=0) JumpFrame=Math.Min(19,(int)(_progress*20)); else WalkFrame=Math.Min(19,(int)(_progress*20)); Invalidate(); }
        };
    }
    private void StopWalk() { _walkTimer.Stop(); _progress=1; WalkFrame=-1; JumpFrame=-1; Invalidate(); }
    public void SetWalkAtlas(Bitmap atlas) { StopWalk(); _walk?.Dispose(); _walk=atlas; }
    public void SetJumpAtlas(Bitmap atlas) { StopWalk(); _jumpAtlas?.Dispose(); _jumpAtlas=atlas; }


    // Same bounded map-1002 crop projection as the existing browser preview.
    public static Point Project(Point p) => new((32*(p.X-p.Y)+13184-14080)/2,
        (16*(p.X+p.Y-971)+8960-5888)/2);

    public void SetImages(Bitmap terrain, Bitmap character)
    {
        _terrain?.Dispose(); _character?.Dispose();
        _terrain=terrain; _character=character; Invalidate();
    }
    public void SetPosition(Point position, bool animate, bool jump)
    {
        var previous = _position;
        Point from = VisualAnchor;
        StopWalk();
        _position=position;
        // Motion is cosmetic; both endpoints come from accepted server replies.
        // Padded sprite must fit both endpoints of the bounded crop.
        bool Fits(Point p) => ExpandedView?FitsView(p):p.X>=40 && p.X<728 && p.Y>=85 && p.Y<501;
        if (jump && HasJump && CanPresent && previous.HasValue && previous.Value!=position &&
            Fits(from) && Fits(SpriteAnchor))
        {
            _from=from; _progress=0; JumpFrame=0; JumpStarts++;
            _walkStart=System.Diagnostics.Stopwatch.GetTimestamp();
            _walkTimer.Start();
        }
        else if (animate && HasWalk && CanPresent && previous is Point p &&
            Math.Abs(p.X-position.X)+Math.Abs(p.Y-position.Y)==1)
        {
            _from=from; _progress=0; WalkFrame=0; WalkStarts++;
            _walkStart=System.Diagnostics.Stopwatch.GetTimestamp();
            _walkTimer.Start();
        }
        Invalidate();
    }
    public void Clear() { StopWalk(); _position=null; _peers=[]; Invalidate(); }

    private void DrawTerrain(Graphics g)
    {
        if(FollowCamera)
        {
            Point origin=CameraOrigin;
            g.DrawImage(ExpandedView?_expandedTerrain!:_terrain!,new Rectangle(0,0,768,512),new Rectangle(origin.X,origin.Y,768,512),GraphicsUnit.Pixel);
        }
        else g.DrawImage(_terrain!, new Rectangle(0,0,768,512));
    }
    private Rectangle SpriteBounds
    {
        get
        {
            Point p=ScreenVisualAnchor; int scale=CameraScale;
            return JumpFrame>=0 ? new(p.X-40*scale,p.Y-85*scale,80*scale,96*scale)
                : new(p.X-32*scale,p.Y-79*scale,64*scale,80*scale);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!CanPresent) return;
        DrawTerrain(e.Graphics);
        using var peer = new Pen(Color.FromArgb(112,191,255), 2);
        foreach (Point position in _peers)
        {
            Point p = ScreenProject(position);
            if (p.X is >= 9 and < 759 && p.Y is >= 9 and < 503)
                e.Graphics.DrawEllipse(peer, p.X-8*CameraScale, p.Y-8*CameraScale, 16*CameraScale, 16*CameraScale);
        }
        using var shadow = new SolidBrush(Color.FromArgb(248,200,106));
        Point anchor=ScreenVisualAnchor; int scale=CameraScale;
        e.Graphics.FillEllipse(shadow,anchor.X-6*scale,anchor.Y-6*scale,12*scale,12*scale);
        if(JumpFrame >= 0 && _jumpAtlas is not null)
            e.Graphics.DrawImage(_jumpAtlas,SpriteBounds,new Rectangle((JumpFrame%5)*160,(JumpFrame/5)*192,160,192),GraphicsUnit.Pixel);
        else if(WalkFrame >= 0 && _walk is not null)
            e.Graphics.DrawImage(_walk,SpriteBounds,new Rectangle((WalkFrame%5)*128,(WalkFrame/5)*160,128,160),GraphicsUnit.Pixel);
        else e.Graphics.DrawImage(_character!,SpriteBounds);
    }

    // Pixel evidence: untouched terrain agrees with the original resampled crop;
    // visible character pixels differ from terrain in the projected sprite region.
    public bool VerifyComposition(Bitmap rendered)
    {
        if (!CanPresent || rendered.Width!=768 || rendered.Height!=512) return false;
        using var background = new Bitmap(768,512);
        using (var g=Graphics.FromImage(background)) DrawTerrain(g);
        var bounds=Rectangle.Intersect(SpriteBounds,new Rectangle(0,0,768,512));
        Point anchor=ScreenVisualAnchor;
        int matching=0, changed=0;
        for(int y=0;y<512;y+=8) for(int x=0;x<768;x+=8)
            if(!bounds.Contains(x,y) && Math.Abs(x-anchor.X)>7*CameraScale && Math.Abs(y-anchor.Y)>7*CameraScale &&
                rendered.GetPixel(x,y).ToArgb()==background.GetPixel(x,y).ToArgb()) matching++;
        for(int y=bounds.Top;y<bounds.Bottom-12*CameraScale;y++) for(int x=bounds.Left;x<bounds.Right;x++)
            if(rendered.GetPixel(x,y).ToArgb()!=background.GetPixel(x,y).ToArgb()) changed++;
        return matching>3000 && changed>100;
    }

    protected override void Dispose(bool disposing)
    {
        if(disposing) { _walkTimer.Stop(); _walkTimer.Dispose(); _walk?.Dispose(); _jumpAtlas?.Dispose(); _terrain?.Dispose(); _character?.Dispose(); _expandedTerrain?.Dispose(); }
        base.Dispose(disposing);
    }
}
