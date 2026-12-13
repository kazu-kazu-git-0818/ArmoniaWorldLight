using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class ConductorPanel : UdonSharpBehaviour
{
    public PrismDesk desk;
    public Animator bloomFader;
    private int lastBloom=-1;
    public GameObject livePage, urlPage, detailPage;
    public RectTransform oldConsole, oldCast, oldVideo, mainHost, castHost, urlHost;
    public Slider[] faders;
    public Text[] values, rows, noiseReadouts, widthReadouts, powerLabels, flashLabels;
    public Image[] pageKeys;
    public Text avatar, holdLabel;
    public Image holdKey;
    public GameObject libraryPanel, opticsPanel;
    public GameObject palettePanel;
    public Text paletteStatus, palettePageStatus;
    public Image[] palettePatternKeys;
    private int paletteHash;
    private bool paletteDrawn;
    public void _OpenPalettes()
    {
        _Flush();
        if(!palettePanel)return;
        palettePanel.SetActive(true);
        previousHash=-1;
        Draw();
    }
    public void _ClosePalettes()
    {
        if(palettePanel)palettePanel.SetActive(false);
    }
    private void RecallPalette(int id)
    {
        if(!desk || (desk.IsStreamDriving()))return;
        desk.requestPalette=id;
        desk._RecallPalette();
        if(ShowPalettes.Match(desk.outConductor)==id)_ClosePalettes();
        previousHash=-1;
        Draw();
    }
    private void DrawPalettes(int[] c)
    {
        if(!palettePanel)return;
        bool locked=desk.IsStreamDriving();
        int stamp=desk.externalMode ? (desk.videoHold?3:locked?2:1) : 0;
        for(int i=20;i<=30;i++)stamp=stamp*31+c[i];
        if(paletteDrawn && paletteHash==stamp)return;
        paletteDrawn=true;paletteHash=stamp;
        int id=ShowPalettes.Match(c);
        string label=id>=0?ShowPalettes.Name(id):c[20]==0?"キュー配色":"カスタム";
        paletteStatus.text="現在の配色　"+label;
        palettePageStatus.text=(locked?(desk.videoHold?"受信途絶・保持中　":"配信受信中・表示のみ　"):desk.externalMode?"配信待機中　":"会場卓　")+label;
        for(int i=0;i<palettePatternKeys.Length;i++)
        {
            var key=palettePatternKeys[i];
            key.color=i==id?chosen:idle;
            key.GetComponent<Button>().interactable=!locked;
        }
    }
    public void _Palette0(){RecallPalette(0);}
    public void _Palette1(){RecallPalette(1);}
    public void _Palette2(){RecallPalette(2);}
    public void _Palette3(){RecallPalette(3);}
    public void _Palette4(){RecallPalette(4);}
    public void _Palette5(){RecallPalette(5);}
    public void _Palette6(){RecallPalette(6);}
    public void _Palette7(){RecallPalette(7);}
    public void _Palette8(){RecallPalette(8);}
    public void _Palette9(){RecallPalette(9);}
    public void _Palette10(){RecallPalette(10);}
    public void _Palette11(){RecallPalette(11);}
    public void _Palette12(){RecallPalette(12);}
    public void _Palette13(){RecallPalette(13);}
    public void _Palette14(){RecallPalette(14);}
    public void _Palette15(){RecallPalette(15);}
    public void _Palette16(){RecallPalette(16);}
    public void _Palette17(){RecallPalette(17);}
    public void _Palette18(){RecallPalette(18);}
    public void _Palette19(){RecallPalette(19);}
    public void _Palette20(){RecallPalette(20);}
    public void _Palette21(){RecallPalette(21);}
    public void _Palette22(){RecallPalette(22);}
    public void _Palette23(){RecallPalette(23);}

    public Slider[] opticalFaders;
    public Text[] opticalValues;
    private int[] opticalChannels={9,10,11,12,8,14,18,19,20,16,21};
    private int[] opticalDraft=new int[11];
    public Image[] apertureModeKeys;
    private int opticalPending;
    private void ApertureMode(int mode){_FlushOptics();desk.requestMixChannel=7;desk.requestMixValue=mode;desk._SetMix(); previousHash=-1;Draw();}
    public void _Envelope0(){ApertureMode(0);}
    public void _Envelope1(){ApertureMode(1);}
    public void _Envelope2(){ApertureMode(2);}
    public void _OpenOptics(){_Flush();opticsPanel.SetActive(true);previousHash=-1;Draw();}
    public void _CloseOptics(){_FlushOptics();opticsPanel.SetActive(false);}
    private void OpticalDrag(int slot)
    {
        if(refreshing || !ready)return;
        opticalDraft[slot]=Mathf.RoundToInt(opticalFaders[slot].value);
        opticalValues[slot].text=OpticalText(slot,opticalDraft[slot]);
        if(opticalPending==0)SendCustomEventDelayedSeconds(nameof(_FlushOptics),.10f);
        opticalPending|=1<<slot;
    }
    private string OpticalText(int slot,int value)
    {
        if(slot<4)return (value/4)+"."+((value%4)*25).ToString("00")+"拍";
        return value+"%";
    }
    public void _FlushOptics()
    {
        int mask=opticalPending;opticalPending=0;
        for(int i=0;i<11;i++)if((mask&(1<<i))!=0){
            desk.requestMixChannel=opticalChannels[i];desk.requestMixValue=opticalDraft[i];desk._SetMix();
        }
        if(mask!=0){previousHash=-1;Draw();}
    }
    public void _Optical0() { OpticalDrag(0); }
    public void _Optical1() { OpticalDrag(1); }
    public void _Optical2() { OpticalDrag(2); }
    public void _Optical3() { OpticalDrag(3); }
    public void _Optical4() { OpticalDrag(4); }
    public void _Optical5() { OpticalDrag(5); }
    public void _Optical6() { OpticalDrag(6); }
    public void _Optical7() { OpticalDrag(7); }
    public void _Optical8() { OpticalDrag(8); }
    public void _Optical9() { OpticalDrag(9); }
    public void _Optical10() { OpticalDrag(10); }

    public void _ShowLooks(){_Flush();libraryPanel.SetActive(true);}
    public void _CloseLooks(){libraryPanel.SetActive(false);}
    private void Recall(int id)
    {
        _Flush();desk.requestFocusLook=id;desk._RecallFocusLook();
        libraryPanel.SetActive(false);previousHash=-1;Draw();
    }
    public void _Focus0() { Recall(0); }
    public void _Focus1() { Recall(1); }
    public void _Focus2() { Recall(2); }
    public void _Focus3() { Recall(3); }
    public void _Focus4() { Recall(4); }
    public void _Focus5() { Recall(5); }
    public void _Focus6() { Recall(6); }
    public void _Focus7() { Recall(7); }
    public void _Focus8() { Recall(8); }
    public void _Focus9() { Recall(9); }
    public void _Focus10() { Recall(10); }
    public void _Focus11() { Recall(11); }
    public void _Focus12() { Recall(12); }
    public void _Focus13() { Recall(13); }
    public void _Focus14() { Recall(14); }
    public void _Focus15() { Recall(15); }
    public void _Focus16() { Recall(16); }
    public void _Focus17() { Recall(17); }
    public void _Focus18() { Recall(18); }
    public void _Focus19() { Recall(19); }
    public void _Focus20() { Recall(20); }
    public void _Focus21() { Recall(21); }
    public void _Focus22() { Recall(22); }
    public void _Focus23() { Recall(23); }
    public void _Focus24() { Recall(24); }
    public void _Focus25() { Recall(25); }
    public void _Focus26() { Recall(26); }
    public void _Focus27() { Recall(27); }
    public void _Focus28() { Recall(28); }
    public void _Focus29() { Recall(29); }

    public Image[] selectKeys, powerKeys, flashKeys, motionKeys, goboKeys, countKeys, paletteKeys, modeKeys, washKeys;
    public Text selectedName, tempo, source;
    public Button[] floorPeriodKeys;
    public Text[] floorPeriodLabels;
    public Selectable[] liveWriteControls;
    public Image venueInputKey, videoInputKey;
    private int lastInputLock = -1;
    public Color[] swatches;
    public Color idle, chosen, running, hot;
    private int target=6, slot, pending, page, previousHash;
    private int[] drafts={0,0,50,0,90,90};
    private bool refreshing, queued, ready;
    private string[] titles={"ムービング","ウォッシュ","レーザー","LEDバー","ブラインダー","演者スポット","全体"};

    public GameObject programPage;
    public Image[] proFields, proSlots;
    public Text[] proReadouts, proSlotLabels;
    public Text proEdit, proState, proSlotState;
    public Button[] proWrites;
    private int[] proDraft = {0,0,0,1,1,1,1,90,90,35,16,4,4,0,64,128};
    private string[] proNames={"適用量","灯体グループ","選択順","ブロック","ウイング","Pan 波形","Tilt 波形","Pan 中心","Tilt 中心","Pan 振幅","Tilt 振幅","Pan 周期","Tilt 周期","Pan 位相","Tilt 位相","灯体間の位相差"};
    private string[] proGroups={"全灯","左","右","奇数","偶数","中央","外側"};
    private string[] proOrders={"左 → 右","右 → 左","中央 → 外","外 → 中央"};
    private string[] proWaves={"固定","サイン","三角","イーズ","のこぎり","逆のこぎり"};
    private string[] proPeriods={"½ 拍","1 拍","2 拍","4 拍","8 拍","16 拍","32 拍","64 拍"};
    private int proIndex, proSlot, proConfirm=-1, proLastHash;
    private bool proDirty, proStarted;
    private string proNote="";

    public void _OpenPro()
    {
        if(!programPage || desk.outProgram==null || desk.outProgram.Length<16)return;
        _Flush();
        programPage.SetActive(true);
        if(!proStarted || !proDirty)ReadPro();
        proStarted=true;
        proConfirm=-1;
        RefreshPro();
    }
    public void _ClosePro(){if(programPage)programPage.SetActive(false);}
    private void ReadPro()
    {
        for(int i=0;i<16;i++)proDraft[i]=desk.outProgram[i];
        if(desk.outPatch!=null && desk.outPatch.Length==7)for(int i=0;i<7;i++)cuePatch[i]=desk.outPatch[i];
        proDirty=false;
    }
    public void _ProRead(){ReadPro();proNote="出力を編集欄に読み込み";proConfirm=-1;RefreshPro();}
    private void RefreshPro(){proLastHash=-1;DrawPro();}
    private void PickPro(int i){proIndex=i;proConfirm=-1;RefreshPro();}
    private void AdjustPro(int delta)
    {
        proDraft[proIndex]=ProgrammerChannels.Clamp(proIndex,proDraft[proIndex]+delta);
        proDirty=true;proNote="";proConfirm=-1;RefreshPro();
    }
    private void ProExample(bool orbit)
    {
        int[] floor={100,0,0,2,1,1,3,90,78,21,5,6,6,0,64,45};
        int[] chorus={100,0,2,1,2,1,1,90,94,56,29,3,3,0,64,180};
        for(int j=0;j<16;j++)proDraft[j]=orbit?chorus[j]:floor[j];
        proDirty=true;proIndex=0;proConfirm=-1;
        proNote=orbit?"サビ・ミラー旋回を編集中":"歌・床なぞりを編集中";
        RefreshPro();
    }
    public void _ProFloor(){ProExample(false);}
    public void _ProOrbit(){ProExample(true);}
    public void _ProDown10(){AdjustPro(-10);}
    public void _ProDown(){AdjustPro(-1);}
    public void _ProUp(){AdjustPro(1);}
    public void _ProUp10(){AdjustPro(10);}
    public void _ProApply()
    {
        if(desk.IsStreamDriving())return;
        CommitCombined();proDirty=false;proConfirm=-1;proNote="編集値を適用";RefreshPro();
    }
    public void _ProRelease()
    {
        if(desk.IsStreamDriving())return;
        desk.requestProgramChannel=0;desk.requestProgramValue=0;desk._SetProgram();
        proDirty=true;proConfirm=-1;proNote="通常キューへ戻りました・下書きを保持";RefreshPro();
    }
    private void PickProSlot(int i){proSlot=i;proConfirm=-1;proNote="";RefreshPro();}
    public void _ProStore()
    {
        if(desk.IsStreamDriving())return;
        if(desk.HasProgramSlot(proSlot) && proConfirm!=proSlot)
        {
            proConfirm=proSlot;proNote="同じ記録ボタンでもう一度押すと上書き";RefreshPro();return;
        }
        if(individualDirty)StoreIndividualDraft(false);else {desk.requestProgramSlot=proSlot;desk._StoreProgramSlot();}proConfirm=-1;
        proNote="再生中の動きを記録";RefreshPro();
    }
    public void _ProGo()
    {
        if(desk.IsStreamDriving() || !desk.HasProgramSlot(proSlot))return;
        desk.requestProgramSlot=proSlot;desk._RecallProgramSlot();individualQueued=false;LoadIndividual();ReadPro();prepareWeight=false;playingSlot=proSlot;
        proConfirm=-1;proNote="選択した動きを再生";RefreshPro();
    }
    private string FormatPro(int field,int value)
    {
        if(field==0)return value+"%";
        if(field==1)return proGroups[Mathf.Clamp(value,0,6)];
        if(field==2)return proOrders[Mathf.Clamp(value,0,3)];
        if(field==5 || field==6)return proWaves[Mathf.Clamp(value,0,5)];
        if(field==7 || field==8)return (value-90)+"°";
        if(field==9 || field==10)return value+"°";
        if(field==11 || field==12)return proPeriods[Mathf.Clamp(value,0,7)];
        if(field>=13)return Mathf.RoundToInt(value*360f/255f)+"°";
        return value.ToString();
    }
    private void DrawPro()
    {
        if(!programPage || !programPage.activeSelf || desk.outProgram==null || desk.outProgram.Length<16)return;
        bool locked=desk.IsStreamDriving();
        int hash=proIndex+proSlot*17+(locked?173:0)+(proDirty?247:0)+proConfirm*431;
        for(int i=0;i<16;i++)hash=hash*31+desk.outProgram[i]+proDraft[i]*257;
        for(int i=0;i<8;i++)hash=hash*31+(desk.HasProgramSlot(i)?1:0);
        if(hash==proLastHash)return;
        proLastHash=hash;
        if(!proDirty)ReadPro();
        for(int i=0;i<16;i++)
        {
            proFields[i].color=i==proIndex?chosen:idle;
            proReadouts[i].text=FormatPro(i,proDraft[i]);
        }
        for(int i=0;i<8;i++)
        {
            proSlots[i].color=i==proSlot?chosen:idle;
            proSlotLabels[i].text=(i+1)+(desk.HasProgramSlot(i)?" ●":" –");
        }
        for(int i=0;i<proWrites.Length;i++)proWrites[i].interactable=!locked;
        proWrites[proWrites.Length-1].interactable=!locked && desk.HasProgramSlot(proSlot);
        proState.text=locked?"配信入力  /  モニター中":(proDirty?"編集待機  /  適用で出力":"会場卓  /  出力と一致");
        proEdit.text=proNames[proIndex]+"   "+FormatPro(proIndex,proDraft[proIndex])+"     出力   "+FormatPro(proIndex,desk.outProgram[proIndex]);
        proSlotState.text="メモリー "+(proSlot+1)+"   "+(desk.HasProgramSlot(proSlot)?"記録済":"空き")+"     "+proNote;
    }
    public void _ProField0(){PickPro(0);}
    public void _ProField1(){PickPro(1);}
    public void _ProField2(){PickPro(2);}
    public void _ProField3(){PickPro(3);}
    public void _ProField4(){PickPro(4);}
    public void _ProField5(){PickPro(5);}
    public void _ProField6(){PickPro(6);}
    public void _ProField7(){PickPro(7);}
    public void _ProField8(){PickPro(8);}
    public void _ProField9(){PickPro(9);}
    public void _ProField10(){PickPro(10);}
    public void _ProField11(){PickPro(11);}
    public void _ProField12(){PickPro(12);}
    public void _ProField13(){PickPro(13);}
    public void _ProField14(){PickPro(14);}
    public void _ProField15(){PickPro(15);}
    public void _ProSlot0(){PickProSlot(0);}
    public void _ProSlot1(){PickProSlot(1);}
    public void _ProSlot2(){PickProSlot(2);}
    public void _ProSlot3(){PickProSlot(3);}
    public void _ProSlot4(){PickProSlot(4);}
    public void _ProSlot5(){PickProSlot(5);}
    public void _ProSlot6(){PickProSlot(6);}
    public void _ProSlot7(){PickProSlot(7);}

    // Two local executor banks use venue defaults until the operator assigns a key.
    public int[] executorDefaults={1,2,3,4,5,6,7,8,9,10,11,12,13,14,101,0};
    public string[] executorLabels=new string[16];
    [System.NonSerialized] public int[] executorMap=new int[16];
    public GameObject executorDeck, executorAssignArea;
    public Image[] executorPads, executorChoices, executorBanks, executorFamilies;
    public Text[] executorPadNames, executorChoiceNames;
    public Text executorDeckStatus, executorHint, executorPageNumber;
    public Button executorSave, executorPrevious, executorFollowing;
    private const string BindingKey="ArmoniaWorldLight.CueLab.Keys.v1";
    private bool mapInitialized, playerMapRestored, assigning;
    private int overriddenKeys, earlyKeys, editedKey=-1, deckBank, actionPage, actionFamily, pendingAction, deckHash;
    private string keyFeedback="";
    private string[] utilityNames={"GO NEXT","HOLD","RESUME","TAKE","RELEASE","LOCATE"};
    private string[] executorGobos={"開放","リング","スリット","ブレイク","花弁"};
    private string[] executorWashes={"キュー","奇数・偶数","左右交互","左 → 右","中央 → 外","拍で点滅"};
    private int[] stageExample={201,202,207,214,218,220,225,230,241,247,261,302,305,314,10,11};
    private int layoutCandidate;
    private bool ValidKeyAction(int a)
    {
        return (a>=0 && a<=14) || (a>=101 && a<=134) || (a>=201 && a<=230) || (a>=241 && a<=264)
            || (a>=301 && a<=305) || (a>=311 && a<=316);
    }
    private int VenueKey(int i)
    {
        if(executorDefaults!=null && executorDefaults.Length==16 && ValidKeyAction(executorDefaults[i]))return executorDefaults[i];
        return i<14?i+1:i==14?101:0;
    }
    private void InitKeys()
    {
        if(mapInitialized)return;
        for(int i=0;i<16;i++)executorMap[i]=VenueKey(i);
        mapInitialized=true;
    }
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if(!Utilities.IsValid(player) || !player.isLocal || playerMapRestored)return;
        InitKeys();playerMapRestored=true;
        // Merge only personal overrides. An edit made while joining takes precedence.
        if(PlayerData.HasKey(player,BindingKey))
        {
            byte[] b=PlayerData.GetBytes(player,BindingKey);
            bool oldFormat=b!=null && b.Length==19 && b[0]==1;
            if(oldFormat || (b!=null && b.Length==35 && b[0]==2))
            {
                int mask=b[1] | (b[2]<<8);
                for(int i=0;i<16;i++)
                {
                    int bit=1<<i;
                    int a=oldFormat?b[i+3]:(b[3+i*2] | (b[4+i*2]<<8));
                    if((earlyKeys&bit)==0 && (mask&bit)!=0 && ValidKeyAction(a))
                    {executorMap[i]=a;overriddenKeys|=bit;}
                }
            }
        }
        if(earlyKeys!=0){earlyKeys=0;SavePersonalKeys();}
        RefreshDeck();
    }
    private void SavePersonalKeys()
    {
        if(!playerMapRestored)return;
        byte[] b=new byte[35];b[0]=2;b[1]=(byte)(overriddenKeys&255);b[2]=(byte)((overriddenKeys>>8)&255);
        for(int i=0;i<16;i++){b[3+i*2]=(byte)(executorMap[i]&255);b[4+i*2]=(byte)(executorMap[i]>>8);}
        PlayerData.SetBytes(BindingKey,b);
    }
    private string ActionName(int a)
    {
        if(a>=1 && a<=8)return "CUE "+a+"  GO";
        if(a>=101 && a<=134)return "FIXTURE "+(a-100).ToString("00");
        if(a>=9 && a<=14)return utilityNames[a-9];
        if(a>=201 && a<=230)return "LOOK  "+FocusLooks.Name(a-201);
        if(a>=241 && a<=264)return "COLOR  "+ShowPalettes.Name(a-241);
        if(a>=301 && a<=305)return "GOBO  "+executorGobos[a-301];
        if(a>=311 && a<=316)return "WASH  "+executorWashes[a-311];
        return "未割当";
    }
    private string KeyName(int i){return (i<8?"A":"B")+(i%8+1);}
    public void _ExecutorOpen()
    {
        if(!executorDeck || !fixtureDesk.activeSelf)return;
        InitKeys();assigning=false;editedKey=-1;layoutCandidate=0;keyFeedback="";proConfirm=-1;
        executorDeck.SetActive(true);RefreshDeck();
    }
    public void _ExecutorClose()
    {
        assigning=false;editedKey=-1;keyFeedback="";
        if(executorDeck)executorDeck.SetActive(false);
        SyncFixtureUI();
    }
    private void ChangeDeckBank(int bank)
    {
        deckBank=bank;editedKey=-1;layoutCandidate=0;keyFeedback="";RefreshDeck();
    }
    public void _ExecutorBankA(){ChangeDeckBank(0);}
    public void _ExecutorBankB(){ChangeDeckBank(1);}
    public void _ExecutorAssign(){assigning=true;editedKey=-1;layoutCandidate=0;keyFeedback="";RefreshDeck();}
    public void _ExecutorCancel(){assigning=false;editedKey=-1;keyFeedback="割当をキャンセル";RefreshDeck();}
    private void ChooseKey(int slot)
    {
        int index=deckBank*8+slot;
        int a=executorMap[index];
        if(assigning)
        {
            editedKey=index;layoutCandidate=0;pendingAction=a;
            actionFamily=a>=311?6:a>=301?5:a>=241?4:a>=201?3:a>=101?1:a>=9 || a==0?2:0;
            int start=FirstAction(actionFamily);actionPage=actionFamily==2?0:(a-start)/8;
            keyFeedback="";RefreshDeck();return;
        }
        bool locked=desk.IsStreamDriving();
        if(locked && ((a>=1 && a<=13) || a>=201))keyFeedback="配信入力中 · 会場出力はロック中";
        else if(a>=1 && a<=8)
        {
            if(desk.HasProgramSlot(a-1)){SelectExecutor(a-1);_FixtureGo();keyFeedback=KeyName(index)+"   CUE "+a+" を再生";}
            else keyFeedback="CUE "+a+" は未記録";
        }
        else if(a==9){_FixtureNext();keyFeedback=playingSlot>=0?"GO NEXT    CUE "+(playingSlot+1):"再生できるキューがありません";}
        else if(a==10 || a==11)
        {
            bool held=(desk.outConductor[0]&128)!=0;
            if(held!=(a==10))desk._MotionHold();
            keyFeedback=a==10?"HOLD   ムービングの軌道を停止":"RESUME   ムービングの軌道を再開";
        }
        else if(a==12){if(individualDirty)_IndividualTake();else _FixtureTake();keyFeedback="TAKE   下書きを出力";}
        else if(a==13){_FixtureRelease();keyFeedback="RELEASE   通常の軌道へ";}
        else if(a==14){_FixtureLocate();keyFeedback="LOCATE   選択灯を基準角へ";}
        else if(a>=101 && a<=134)
        {
            _IndividualOpen();SetFamilyView(0);groupMode=false;requestFixtureNumber=a-100;_SelectIndividualNumber();
            keyFeedback=ActionName(a)+" を選択";
        }
        else if(a>=201 && a<=230)
        {
            queuedLive=false;Recall(a-201);playingSlot=-1;keyFeedback=ActionName(a);
        }
        else if(a>=241 && a<=264){RecallPalette(a-241);keyFeedback=ActionName(a);}
        else if(a>=301 && a<=305){Gobo(a-301);keyFeedback=ActionName(a);}
        else if(a>=311 && a<=316){Wash(a-311);keyFeedback=ActionName(a);}
        else keyFeedback=KeyName(index)+" は未割当";
        RefreshDeck();
    }
    public void _ExecutorPad1(){ChooseKey(0);}
    public void _ExecutorPad2(){ChooseKey(1);}
    public void _ExecutorPad3(){ChooseKey(2);}
    public void _ExecutorPad4(){ChooseKey(3);}
    public void _ExecutorPad5(){ChooseKey(4);}
    public void _ExecutorPad6(){ChooseKey(5);}
    public void _ExecutorPad7(){ChooseKey(6);}
    public void _ExecutorPad8(){ChooseKey(7);}
    private void SetFamily(int f){if(!assigning || editedKey<0)return;actionFamily=f;actionPage=0;RefreshDeck();}
    public void _ExecutorCueList(){SetFamily(0);}
    public void _ExecutorFixtureList(){SetFamily(1);}
    public void _ExecutorFunctionList(){SetFamily(2);}
    public void _ExecutorLookList(){SetFamily(3);}
    public void _ExecutorPaletteList(){SetFamily(4);}
    public void _ExecutorGoboList(){SetFamily(5);}
    public void _ExecutorWashList(){SetFamily(6);}
    private int FamilyCount(int family)
    {return family==0?8:family==1?34:family==2?7:family==3?30:family==4?24:family==5?5:6;}
    private int FirstAction(int family)
    {return family==0?1:family==1?101:family==2?9:family==3?201:family==4?241:family==5?301:311;}
    private int ChoiceAction(int slot)
    {
        int index=actionPage*8+slot;
        if(index>=FamilyCount(actionFamily))return -1;
        return actionFamily==2 && index==6?0:FirstAction(actionFamily)+index;
    }
    private void ChooseAction(int slot)
    {
        if(!assigning || editedKey<0)return;
        int action=ChoiceAction(slot);if(action<0)return;
        pendingAction=action;RefreshDeck();
    }
    public void _ExecutorChoice1(){ChooseAction(0);}
    public void _ExecutorChoice2(){ChooseAction(1);}
    public void _ExecutorChoice3(){ChooseAction(2);}
    public void _ExecutorChoice4(){ChooseAction(3);}
    public void _ExecutorChoice5(){ChooseAction(4);}
    public void _ExecutorChoice6(){ChooseAction(5);}
    public void _ExecutorChoice7(){ChooseAction(6);}
    public void _ExecutorChoice8(){ChooseAction(7);}
    public void _ExecutorPrev(){if(actionPage>0)actionPage--;RefreshDeck();}
    public void _ExecutorFollowing(){if((actionPage+1)*8<FamilyCount(actionFamily))actionPage++;RefreshDeck();}
    public void _ExecutorExample(){if(!assigning)return;layoutCandidate=1;editedKey=-1;RefreshDeck();}
    public void _ExecutorVenue(){if(!assigning)return;layoutCandidate=2;editedKey=-1;RefreshDeck();}
    public void _ExecutorSave()
    {
        if(assigning && layoutCandidate!=0)
        {
            overriddenKeys=0;
            for(int i=0;i<16;i++)
            {
                executorMap[i]=layoutCandidate==1?stageExample[i]:VenueKey(i);
                if(executorMap[i]!=VenueKey(i))overriddenKeys|=1<<i;
            }
            if(playerMapRestored)SavePersonalKeys();else earlyKeys=65535;
            keyFeedback=layoutCandidate==1?"本番パッド例を割当":"会場の既定割当に復帰";
            assigning=false;layoutCandidate=0;editedKey=-1;RefreshDeck();return;
        }
        if(!assigning || editedKey<0 || !ValidKeyAction(pendingAction))return;
        int bit=1<<editedKey;
        executorMap[editedKey]=pendingAction;
        if(pendingAction==VenueKey(editedKey))overriddenKeys&=~bit;else overriddenKeys|=bit;
        if(playerMapRestored)SavePersonalKeys();else earlyKeys|=bit;
        keyFeedback=KeyName(editedKey)+"  に  "+ActionName(pendingAction)+"  を割当";
        assigning=false;editedKey=-1;RefreshDeck();
    }
    private void RefreshDeck(){deckHash=-1;DrawDeck();}
    private void DrawDeck()
    {
        if(!executorDeck || !executorDeck.activeInHierarchy || !desk || desk.outConductor==null)return;
        int occupied=0;for(int i=0;i<8;i++)if(desk.HasProgramSlot(i))occupied|=1<<i;
        bool held=(desk.outConductor[0]&128)!=0;
        int current=desk.MotionSlotIsOnAir(playingSlot)?playingSlot:-1;
        bool locked=desk.IsStreamDriving();
        int h=occupied+(held?256:0)+(writeLive?512:0)+(locked?1024:0)+(proDirty?2048:0)+4096*(current+1);
        if(h==deckHash)return;deckHash=h;
        executorDeckStatus.text=(locked?"配信受信 · 閲覧":writeLive?"LIVE · 編集を出力":"BLIND · 下書き")+
            (proDirty?"  ●":"")+(held?"    /    HOLD":"    /    RUN")+(current>=0?"    /    CUE "+(current+1):"");
        for(int i=0;i<2;i++)executorBanks[i].color=i==deckBank?chosen:idle;
        for(int i=0;i<8;i++)
        {
            int index=deckBank*8+i;int a=executorMap[index];
            string custom="";
            if(a!=0 && executorLabels!=null && executorLabels.Length==16 && executorMap[index]==VenueKey(index) && executorLabels[index]!=null)custom=executorLabels[index];
            if(custom.Length>16)custom=custom.Substring(0,16);
            bool cue=a>=1 && a<=8, stored=cue && (occupied&(1<<(a-1)))!=0;
            string state=cue?(stored?(a-1==current?"  · ON AIR":"  · READY"):"  · 未記録"):"";
            executorPadNames[i].text=KeyName(index)+(custom.Length==0?"":"   "+custom)+"\n"+ActionName(a)+state;
            executorPads[i].color=assigning && editedKey==index?hot:!assigning && ((stored && a-1==current) || (a==10 && held))?chosen:idle;
        }
        executorAssignArea.SetActive(assigning);
        if(!assigning){executorHint.text=keyFeedback.Length>0?keyFeedback:"キーを押して実行   /   割当を変更するときは「ASSIGN」";return;}
        executorHint.text=layoutCandidate!=0?(layoutCandidate==1?"本番パッド例":"会場の既定値")+" で A・B 全16キーを置換します。確定またはキャンセル。":
            editedKey<0?"① 割当先のパッドを選択":KeyName(editedKey)+"    "+ActionName(executorMap[editedKey])+"   →   "+ActionName(pendingAction);
        bool selected=editedKey>=0;
        for(int i=0;i<executorFamilies.Length;i++){executorFamilies[i].color=i==actionFamily?chosen:idle;executorFamilies[i].GetComponent<Button>().interactable=selected;}
        executorSave.interactable=selected || layoutCandidate!=0;
        executorPrevious.interactable=selected && actionPage>0;
        executorFollowing.interactable=selected && (actionPage+1)*8<FamilyCount(actionFamily);
        executorPageNumber.text=(actionPage+1)+" / "+((FamilyCount(actionFamily)+7)/8);
        for(int i=0;i<8;i++)
        {
            int a=ChoiceAction(i);executorChoices[i].GetComponent<Button>().interactable=selected && a>=0;
            executorChoices[i].color=selected && a==pendingAction?chosen:idle;
            executorChoiceNames[i].text=a>=0?ActionName(a):"";
        }
    }

    public GameObject fixtureDesk;
    public Image[] fixtureKeys, operationKeys, executorKeys, axisKeys;
    public Text[] axisValues, executorNames;
    public Slider[] axisFaders;
    public Text fixtureReadout, editorReadout, executorReadout, modeReadout;
    public Image liveArmKey, thruKey, fineKey;
    public Button takeButton, storeButton, goButton, nextButton, releaseButton, fixtureHoldButton;
    private int[] cuePatch={255,255,255,255,3,0,3};
    private int[] axisMap={7,8,9,10,0};
    private string[] axisNames={"PAN 中心","TILT 中心","PAN 振幅","TILT 振幅","適用量","FADE"};
    private bool[] effectiveHeads=new bool[34];
    private int lastSelectionHash=-1, effectiveCount;
    private bool prepareWeight, writeLive, queuedLive, fineStep, thruArmed, deskDrawing;
    private int opMode, anchorFixture=-1, selectedAxis, playingSlot=-1, deskHash;
    private string deskNote="";

    public void _OpenFixtureDesk()
    {
        if(!fixtureDesk || desk.outPatch==null || desk.outPatch.Length!=7)return;
        _Flush();programPage.SetActive(false);fixtureDesk.SetActive(true);
        if(!proDirty)ReadForFixtureEdit();
        proStarted=true;proConfirm=-1;writeLive=false;thruArmed=false;deskNote="";
        SyncFixtureUI();
    }
    private void LeaveFixtureDesk()
    {
        if(!fixtureDesk || !fixtureDesk.activeSelf)return;
        if(individualPage && individualPage.activeSelf)_IndividualBack();
        if(executorDeck && executorDeck.activeSelf)_ExecutorClose();
        if(queuedLive && writeLive)_CommitFixtureDesk();
        queuedLive=false;writeLive=false;thruArmed=false;proConfirm=-1;
        fixtureDesk.SetActive(false);
    }
    public void _FixtureExit(){LeaveFixtureDesk();Draw();}
    public void _FixtureDetails(){LeaveFixtureDesk();_OpenPro();}
    private void SyncFixtureUI(){deskHash=-1;DrawFixtureDesk();}
    private void MarkFixtureEdit()
    {
        proDirty=true;proConfirm=-1;deskNote="";
        if(writeLive && !desk.IsStreamDriving() && !queuedLive)
        {
            queuedLive=true;SendCustomEventDelayedSeconds(nameof(_CommitFixtureDesk),.08f);
        }
        SyncFixtureUI();
    }
    private void CommitCombined()
    {
        for(int i=0;i<16;i++)desk.requestProgram[i]=proDraft[i];
        for(int i=0;i<7;i++)desk.requestPatch[i]=cuePatch[i];
        desk._ApplyMotionCue();prepareWeight=false;proDirty=false;proConfirm=-1;
    }
    public void _CommitFixtureDesk()
    {
        if(!queuedLive)return;
        queuedLive=false;
        if(!writeLive || desk.IsStreamDriving() || !fixtureDesk.activeSelf)return;
        CommitCombined();SyncFixtureUI();
    }
    public void _FixtureTake()
    {
        if(desk.IsStreamDriving())return;
        queuedLive=false;CommitCombined();deskNote="下書きを出力";SyncFixtureUI();
    }
    public void _FixtureArm()
    {
        if(desk.IsStreamDriving())return;
        if(writeLive){_CommitFixtureDesk();writeLive=false;deskNote="編集を下書きに切替";}
        else {writeLive=true;if(proDirty)CommitCombined();deskNote="フェーダー操作を出力中";}
        SyncFixtureUI();
    }
    private void ReadForFixtureEdit()
    {
        ReadPro();
        prepareWeight=proDraft[0]==0;
        if(prepareWeight)proDraft[0]=100;
    }
    public void _FixtureRead(){queuedLive=false;ReadForFixtureEdit();proConfirm=-1;deskNote="出力を読込";SyncFixtureUI();}
    public void _FixtureLocate()
    {
        proDraft[0]=100;proDraft[5]=0;proDraft[6]=0;proDraft[7]=90;proDraft[8]=90;
        MarkFixtureEdit();deskNote="選択灯を基準位置で静止";SyncFixtureUI();
    }
    public void _FixtureGroup(){cuePatch[5]=0;thruArmed=false;anchorFixture=-1;MarkFixtureEdit();}
    public void _FixtureAll(){proDraft[1]=0;for(int i=0;i<5;i++)cuePatch[i]=i==4?3:255;cuePatch[5]=1;anchorFixture=-1;thruArmed=false;MarkFixtureEdit();}
    public void _FixtureClear(){for(int i=0;i<5;i++)cuePatch[i]=0;cuePatch[5]=1;thruArmed=false;anchorFixture=-1;MarkFixtureEdit();}
    private void SelectPatchOperation(int mode){opMode=mode;thruArmed=false;proConfirm=-1;SyncFixtureUI();}
    public void _FixtureReplace(){SelectPatchOperation(0);}
    public void _FixtureAdd(){SelectPatchOperation(1);}
    public void _FixtureRemove(){SelectPatchOperation(2);}
    public void _FixtureThru(){thruArmed=!thruArmed && anchorFixture>=0;proConfirm=-1;SyncFixtureUI();}
    private bool IsPatched(int number){int i=number-1;return (cuePatch[i/8] & (1<<(i%8)))!=0;}
    private void SelectFixture(int number)
    {
        int first=thruArmed && anchorFixture>0?Mathf.Min(anchorFixture,number):number;
        int last=thruArmed && anchorFixture>0?Mathf.Max(anchorFixture,number):number;
        if(opMode==0 || (cuePatch[5]==0 && opMode==1))for(int i=0;i<5;i++)cuePatch[i]=0;
        if(cuePatch[5]==0 && opMode==2)for(int i=0;i<5;i++)cuePatch[i]=i==4?3:255;
        for(int j=first-1;j<last;j++)
        {
            int bit=1<<(j%8);
            if(opMode==2)cuePatch[j/8]&=~bit;else cuePatch[j/8]|=bit;
        }
        anchorFixture=number;thruArmed=false;cuePatch[5]=1;MarkFixtureEdit();
    }
    private int AxisValue(int index){return index==5?cuePatch[6]:proDraft[axisMap[index]];}
    private void SetAxis(int index,int value)
    {
        selectedAxis=index;
        if(index==4)prepareWeight=false;
        if(index==5)cuePatch[6]=Mathf.Clamp(value,0,100);
        else proDraft[axisMap[index]]=ProgrammerChannels.Clamp(axisMap[index],value);
        MarkFixtureEdit();
    }
    private void FaderChanged(int index)
    {
        if(!deskDrawing && fixtureDesk.activeSelf)SetAxis(index,Mathf.RoundToInt(axisFaders[index].value));
    }
    private void FocusAxis(int index){selectedAxis=index;proConfirm=-1;SyncFixtureUI();}
    public void _FixtureFine(){fineStep=!fineStep;SyncFixtureUI();}
    public void _FixtureMinus(){SetAxis(selectedAxis,AxisValue(selectedAxis)-(fineStep?1:5));}
    public void _FixturePlus(){SetAxis(selectedAxis,AxisValue(selectedAxis)+(fineStep?1:5));}
    private void SelectExecutor(int index){proSlot=index;proConfirm=-1;deskNote="";SyncFixtureUI();}
    public void _FixtureStore()
    {
        if(desk.IsStreamDriving())return;
        if(desk.HasProgramSlot(proSlot) && proConfirm!=proSlot){proConfirm=proSlot;deskNote="同じ RECORD をもう一度押して上書き";SyncFixtureUI();return;}
        for(int i=0;i<16;i++)desk.requestProgram[i]=proDraft[i];
        for(int i=0;i<7;i++)desk.requestPatch[i]=cuePatch[i];
        if(individualDirty)StoreIndividualDraft(false);else {desk.requestProgramSlot=proSlot;desk._StoreMotionDraft();}proConfirm=-1;
        deskNote="下書きを記録";SyncFixtureUI();
    }
    public void _FixtureGo()
    {
        if(desk.IsStreamDriving() || !desk.HasProgramSlot(proSlot))return;
        queuedLive=false;desk.requestProgramSlot=proSlot;desk._RecallProgramSlot();individualQueued=false;LoadIndividual();ReadPro();prepareWeight=false;playingSlot=proSlot;
        proConfirm=-1;deskNote="キューを再生";SyncFixtureUI();
    }
    public void _FixtureRelease()
    {
        if(desk.IsStreamDriving())return;
        queuedLive=false;writeLive=false;desk.requestProgramChannel=0;desk.requestProgramValue=0;
        desk._SetProgram();proDirty=true;playingSlot=-1;proConfirm=-1;deskNote="通常の軌道へ復帰";SyncFixtureUI();
    }
    public void _FixtureNext()
    {
        if(desk.IsStreamDriving())return;
        int start=desk.MotionSlotIsOnAir(playingSlot)?playingSlot:proSlot-1;
        for(int i=1;i<=8;i++){int slot=(start+i)%8;if(desk.HasProgramSlot(slot)){proSlot=slot;_FixtureGo();return;}}
    }
    private string AxisText(int index,int value)
    {
        if(index==5)return (value/10)+"."+(value%10)+" s";
        return FormatPro(axisMap[index],value);
    }
    private void DrawFixtureDesk()
    {
        if(!fixtureDesk || !fixtureDesk.activeSelf || desk.outPatch==null || desk.outPatch.Length!=7)return;
        DrawIndividual();
        if(individualPage && individualPage.activeSelf)return;
        bool locked=desk.IsStreamDriving();
        if(locked){writeLive=false;queuedLive=false;}
        DrawDeck();
        if(!proDirty){ReadPro();if(prepareWeight && proDraft[0]==0)proDraft[0]=100;}
        int hash=(thruArmed?11:3)+selectedAxis*7+opMode*37+anchorFixture*53+proSlot*103+proConfirm*173+playingSlot*217;
        hash=hash*31+(fineStep?1:0);hash=hash*31+(locked?1:0);hash=hash*31+(writeLive?1:0);hash=hash*31+(proDirty?1:0);
        for(int i=0;i<16;i++)hash=hash*31+proDraft[i]+desk.outProgram[i]*257;
        for(int i=0;i<7;i++)hash=hash*31+cuePatch[i]+desk.outPatch[i]*257;
        int occupied=0;
        for(int i=0;i<8;i++)if(desk.HasProgramSlot(i))occupied|=1<<i;
        hash=hash*31+occupied;hash=hash*31+(desk.outConductor[0]&128);
        if(hash==deskHash)return;
        deskHash=hash;deskDrawing=true;
        int selectionHash=proDraft[1];
        for(int i=0;i<6;i++)selectionHash=selectionHash*31+cuePatch[i];
        if(selectionHash!=lastSelectionHash)
        {
            lastSelectionHash=selectionHash;effectiveCount=0;
            for(int rig=0;rig<3;rig++)
            {
                int size=rig==0?8:rig==1?24:32;
                for(int j=0;j<size;j++)
                {
                    int n=MotionProgram.FixtureNumber(rig,j);if(n==0)continue;
                    bool applies=MotionProgram.LaneForPatch(proDraft,rig,j,cuePatch)>=0;
                    effectiveHeads[n-1]=applies;if(applies)effectiveCount++;
                }
            }
        }
        for(int i=0;i<34;i++)fixtureKeys[i].color=effectiveHeads[i]?chosen:idle;
        for(int i=0;i<3;i++)operationKeys[i].color=opMode==i?chosen:idle;
        thruKey.color=thruArmed?hot:idle;fineKey.color=fineStep?chosen:idle;
        liveArmKey.color=writeLive?hot:idle;
        liveArmKey.GetComponentInChildren<Text>().text=writeLive?"LIVE → BLIND":"BLIND → LIVE";
        modeReadout.text=locked?"配信受信中  /  閲覧":(writeLive?"LIVE   操作を出力":"BLIND   下書き")+(proDirty?"  •  未反映":"");
        fixtureReadout.text=(cuePatch[5]==0?"グループ":"番号指定")+"  /  "+proGroups[proDraft[1]]+"  ·  "+effectiveCount+" / 34"+(thruArmed?"    THRU 終点を選択":"");
        for(int i=0;i<6;i++)
        {
            int value=AxisValue(i);axisFaders[i].SetValueWithoutNotify(value);
            axisValues[i].text=AxisText(i,value);axisKeys[i].color=i==selectedAxis?chosen:idle;
        }
        for(int i=0;i<8;i++)
        {
            bool used=(occupied&(1<<i))!=0;
            executorNames[i].text=(i+1)+(used?" ●":" –");executorKeys[i].color=i==proSlot?chosen:idle;
        }
        int actual=selectedAxis==5?desk.outPatch[6]:desk.outProgram[axisMap[selectedAxis]];
        editorReadout.text=axisNames[selectedAxis]+"    "+AxisText(selectedAxis,AxisValue(selectedAxis))+"    /    出力 "+AxisText(selectedAxis,actual);
        executorReadout.text="選択 "+(proSlot+1)+(playingSlot>=0?"    前回 GO "+(playingSlot+1):"")+"    "+deskNote;
        if(fixtureHoldButton)
        {
            bool held=(desk.outConductor[0]&128)!=0;fixtureHoldButton.interactable=!locked;
            fixtureHoldButton.image.color=held?hot:idle;
            fixtureHoldButton.GetComponentInChildren<Text>().text=held?"RESUME  再開":"HOLD  軌道停止";
        }
        if(releaseButton)releaseButton.interactable=!locked && desk.outProgram[0]!=0;
        takeButton.interactable=!locked;liveArmKey.GetComponent<Button>().interactable=!locked;
        storeButton.interactable=!locked;goButton.interactable=!locked && desk.HasProgramSlot(proSlot);nextButton.interactable=!locked&&occupied!=0;
        deskDrawing=false;
    }
    public void _Fixture1(){SelectFixture(1);}
    public void _Fixture2(){SelectFixture(2);}
    public void _Fixture3(){SelectFixture(3);}
    public void _Fixture4(){SelectFixture(4);}
    public void _Fixture5(){SelectFixture(5);}
    public void _Fixture6(){SelectFixture(6);}
    public void _Fixture7(){SelectFixture(7);}
    public void _Fixture8(){SelectFixture(8);}
    public void _Fixture9(){SelectFixture(9);}
    public void _Fixture10(){SelectFixture(10);}
    public void _Fixture11(){SelectFixture(11);}
    public void _Fixture12(){SelectFixture(12);}
    public void _Fixture13(){SelectFixture(13);}
    public void _Fixture14(){SelectFixture(14);}
    public void _Fixture15(){SelectFixture(15);}
    public void _Fixture16(){SelectFixture(16);}
    public void _Fixture17(){SelectFixture(17);}
    public void _Fixture18(){SelectFixture(18);}
    public void _Fixture19(){SelectFixture(19);}
    public void _Fixture20(){SelectFixture(20);}
    public void _Fixture21(){SelectFixture(21);}
    public void _Fixture22(){SelectFixture(22);}
    public void _Fixture23(){SelectFixture(23);}
    public void _Fixture24(){SelectFixture(24);}
    public void _Fixture25(){SelectFixture(25);}
    public void _Fixture26(){SelectFixture(26);}
    public void _Fixture27(){SelectFixture(27);}
    public void _Fixture28(){SelectFixture(28);}
    public void _Fixture29(){SelectFixture(29);}
    public void _Fixture30(){SelectFixture(30);}
    public void _Fixture31(){SelectFixture(31);}
    public void _Fixture32(){SelectFixture(32);}
    public void _Fixture33(){SelectFixture(33);}
    public void _Fixture34(){SelectFixture(34);}
    public void _DeskAxis0(){FocusAxis(0);}
    public void _DeskAxis1(){FocusAxis(1);}
    public void _DeskAxis2(){FocusAxis(2);}
    public void _DeskAxis3(){FocusAxis(3);}
    public void _DeskAxis4(){FocusAxis(4);}
    public void _DeskAxis5(){FocusAxis(5);}
    public void _DeskFader0(){FaderChanged(0);}
    public void _DeskFader1(){FaderChanged(1);}
    public void _DeskFader2(){FaderChanged(2);}
    public void _DeskFader3(){FaderChanged(3);}
    public void _DeskFader4(){FaderChanged(4);}
    public void _DeskFader5(){FaderChanged(5);}
    public void _Executor0(){SelectExecutor(0);}
    public void _Executor1(){SelectExecutor(1);}
    public void _Executor2(){SelectExecutor(2);}
    public void _Executor3(){SelectExecutor(3);}
    public void _Executor4(){SelectExecutor(4);}
    public void _Executor5(){SelectExecutor(5);}
    public void _Executor6(){SelectExecutor(6);}
    public void _Executor7(){SelectExecutor(7);}

    private void Start()
    {
        Mount(oldConsole,mainHost,.78f);
        Mount(oldCast,castHost,.58f);
        Mount(oldVideo,urlHost,.94f);
        ready=true;
        Page(0);
        _Poll();
    }
    private void Mount(RectTransform surface,RectTransform host,float scale)
    {
        if(!surface || !host)return;
        surface.SetParent(host,false);
        surface.localRotation=Quaternion.identity;
        surface.localScale=Vector3.one*scale;
        surface.anchoredPosition=Vector2.zero;
        surface.gameObject.SetActive(true);
    }
    private void Page(int value)
    {
        if(opticsPanel){_FlushOptics();opticsPanel.SetActive(false);}
        if(libraryPanel)libraryPanel.SetActive(false);
        _ClosePalettes();
        LeaveFixtureDesk();
        if(programPage)programPage.SetActive(false);
        page=value;
        livePage.SetActive(value==0);
        urlPage.SetActive(value==1);
        detailPage.SetActive(value>=2);
        mainHost.gameObject.SetActive(value==2);
        castHost.gameObject.SetActive(value==3);
        previousHash=-1;
        Draw();
    }
    public void _Live(){Page(0);}
    public void _URL(){Page(1);}
    public void _Banks(){Page(2);}
    public void _FX(){Page(3);}
    public void _Poll(){Draw();SendCustomEventDelayedSeconds(nameof(_Poll),.17f);}
    private void Draw()
    {
        if(!ready || !desk || desk.outConductor==null || desk.outConductor.Length<32) return;
        if(bloomFader && lastBloom!=desk.outBloom)
        {
            lastBloom=desk.outBloom;bloomFader.speed=0f;
            bloomFader.Play("Base Layer.Bloom",0,Mathf.Clamp01(lastBloom/100f));
        }
        DrawFixtureDesk();
        DrawPro();
        int[] c=desk.outConductor;
        int hash=target+slot*11+page*79;
        for(int i=0;i<32;i++)hash=hash*31+c[i];
        for(int i=0;i<22;i++)hash=hash*31+desk.outMix[i];
        hash=hash*31+desk.outMix[17];hash=hash*31+desk.outMix[21];hash=hash*31+desk.outLevel;
        hash=hash*31+desk.outBpm;hash=hash*31+desk.draftBpm;hash=hash*31+(desk.outBlackout?1:0);
        hash=hash*31+(desk.externalMode?1:0);hash=hash*31+(desk.videoLive?1:0);hash=hash*31+(desk.videoHold?1:0);
        hash=hash*31+desk.outCue;hash=hash*31+desk.outDance;hash=hash*31+desk.outTurn;
        if(hash==previousHash)return;
        previousHash=hash;refreshing=true;
        DrawPalettes(c);
        bool locked = desk.IsStreamDriving();
        string input = locked ? (desk.videoHold ? "受信途絶・光を保持" : "配信中・閲覧のみ") : desk.externalMode ? "信号待ち・操作可" : "会場卓で操作中";
        source.text = desk.outBlackout ? "暗転中 / " + input : input;
        if (liveWriteControls != null && lastInputLock != (locked ? 1 : 0))
        {
            lastInputLock = locked ? 1 : 0;
            for (int i = 0; i < liveWriteControls.Length; i++)
                liveWriteControls[i].interactable = !locked;
            if (locked) { pending = 0; opticalPending = 0; }
        }
        if (venueInputKey) venueInputKey.color = desk.externalMode ? idle : chosen;
        if (videoInputKey) videoInputKey.color = desk.externalMode ? chosen : idle;
        if (floorPeriodKeys != null && floorPeriodKeys.Length == 2)
        {
            for (int i = 0; i < 2; i++)
            {
                int beats = i == 0 ? 32 : 64;
                floorPeriodKeys[i].interactable = !locked && desk.outCue == 1;
                floorPeriodKeys[i].image.color = desk.outCue == 1 && desk.outDance == 2 && desk.outTurn == i+2 && c[17] == 0 ? chosen : idle;
                floorPeriodLabels[i].text = beats + "拍 / " + Mathf.RoundToInt(beats * 60f / Mathf.Max(1,desk.outBpm)) + "秒";
            }
        }
        if(opticsPanel && opticsPanel.activeSelf && opticalFaders!=null)
        {
            if(apertureModeKeys!=null && apertureModeKeys.Length==3)Mark(apertureModeKeys,desk.outMix[7]);
            for(int i=0;i<11;i++)if((opticalPending & (1<<i))==0){
                int v=desk.outMix[opticalChannels[i]];opticalFaders[i].value=v;
                opticalValues[i].text=OpticalText(i,v);
            }
        }
        if(holdLabel && holdKey)
        {
            bool held=(c[0]&128)!=0;
            holdLabel.text=held?"動きを再開":"動きを停止";holdKey.color=held?hot:idle;
        }
        avatar.text=desk.outMix[21]+"%";
        tempo.text="本番 "+desk.outBpm+"　予約 "+desk.draftBpm;
        Mark(pageKeys,page);
        for(int i=0;i<7;i++)
        {
            rows[i].text=Level(i)+"%";noiseReadouts[i].text=c[2+i]+"%";widthReadouts[i].text=c[9+i]+"%";
            selectKeys[i].color=i==target?chosen:idle;
            powerKeys[i].color=(c[0]&(1<<i))!=0?running:idle;
            bool strobes=(c[1]&(1<<i))!=0;
            flashKeys[i].color=strobes?hot:idle;
            powerLabels[i].text=(c[0]&(1<<i))!=0?"ON":"OFF";
            flashLabels[i].text=strobes?"点滅中":"停止";
        }
        selectedName.text=titles[target]+"の調整";
        for(int i=0;i<6;i++)
        {
            int v=i==0?Level(target):i==1?c[2+target]:i==2?c[9+target]:i==3?c[16]:c[14+i];
            if((pending & (1<<i))==0)faders[i].value=v;
            values[i].text=Format(i,(int)faders[i].value);
        }
        Mark(motionKeys,c[17]);Mark(goboKeys,desk.outMix[17]);Mark(countKeys,c[20]);Mark(modeKeys,c[21]);Mark(washKeys,c[31]);
        for(int i=0;i<3;i++)
        {
            int n=22+i*3;
            paletteKeys[i].color=new Color(c[n]/255f,c[n+1]/255f,c[n+2]/255f);
            paletteKeys[i].transform.localScale=Vector3.one*(slot==i?1.08f:1f);
        }
        refreshing=false;
    }
    private int Level(int i){return i==6?desk.outLevel:desk.outMix[i];}
    private string Format(int i,int v){if(i<=2)return v+"%";if(i==3)return v==0?"キュー":v+"本";return (v-90)+"°";}
    private void Mark(Image[] keys,int pos){for(int i=0;i<keys.Length;i++)keys[i].color=i==pos?chosen:idle;}
    private void Select(int index){_Flush();target=index;previousHash=-1;Draw();}
    private void Set(int ch,int value){desk.requestConductorChannel=ch;desk.requestConductorValue=value;desk._SetConductor();}
    private void Toggle(int channel,int index){Set(channel,desk.outConductor[channel]^(1<<index));Draw();}
    private void Power(int i){Toggle(0,i);}
    private void Flash(int i){Toggle(1,i);}
    private void Motion(int i){Set(17,i);Draw();}
    private void Gobo(int i){desk.requestMixChannel=17;desk.requestMixValue=i;desk._SetMix();Draw();}
    private void Count(int i){Set(20,i);Draw();}
    private void Mode(int i){Set(21,i);Draw();}
    private void Wash(int i){Set(31,i);Draw();}
    private void Slot(int i){slot=i;previousHash=-1;Draw();}
    private void Swatch(int i)
    {
        Color col=swatches[i];
        desk.requestColorSlot=slot;desk.requestColor=col;desk._SetConductorColor();
        Draw();
    }
    private void Drag(int i)
    {
        if(refreshing || !ready)return;
        drafts[i]=Mathf.RoundToInt(faders[i].value);
        values[i].text=Format(i,drafts[i]);
        pending|=1<<i;
        if(!queued){queued=true;SendCustomEventDelayedSeconds(nameof(_Flush),.08f);}
    }
    public void _Flush()
    {
        queued=false;
        int mask=pending;pending=0;
        if(mask==0)return;
        for(int i=0;i<6;i++) if((mask&(1<<i))!=0)
        {
            if(i==0)
            {
                desk.requestMixValue=drafts[0];
                if(target==6)desk._SetMasterLevel();else {desk.requestMixChannel=target;desk._SetMix();}
            }
            else Set(i==1?2+target:i==2?9+target:i==3?16:14+i,drafts[i]);
        }
        previousHash=-1;Draw();
    }
    public void _TempoMinus10(){desk.draftBpm=Mathf.Clamp(desk.draftBpm-10,40,240);Draw();}
    public void _TempoPlus10(){desk.draftBpm=Mathf.Clamp(desk.draftBpm+10,40,240);Draw();}
    public void _Group0() { Select(0); }
    public void _Group1() { Select(1); }
    public void _Group2() { Select(2); }
    public void _Group3() { Select(3); }
    public void _Group4() { Select(4); }
    public void _Group5() { Select(5); }
    public void _Group6() { Select(6); }
    public void _Power0() { Power(0); }
    public void _Power1() { Power(1); }
    public void _Power2() { Power(2); }
    public void _Power3() { Power(3); }
    public void _Power4() { Power(4); }
    public void _Power5() { Power(5); }
    public void _Power6() { Power(6); }
    public void _Strobe0() { Flash(0); }
    public void _Strobe1() { Flash(1); }
    public void _Strobe2() { Flash(2); }
    public void _Strobe3() { Flash(3); }
    public void _Strobe4() { Flash(4); }
    public void _Strobe5() { Flash(5); }
    public void _Strobe6() { Flash(6); }
    public void _Motion0() { Motion(0); }
    public void _Motion1() { Motion(1); }
    public void _Motion2() { Motion(2); }
    public void _Motion3() { Motion(3); }
    public void _Motion4() { Motion(4); }
    public void _Motion5() { Motion(5); }
    public void _Motion6() { Motion(6); }
    public void _Motion7() { Motion(7); }
    public void _Gobo0() { Gobo(0); }
    public void _Gobo1() { Gobo(1); }
    public void _Gobo2() { Gobo(2); }
    public void _Gobo3() { Gobo(3); }
    public void _Gobo4() { Gobo(4); }
    public void _Count0() { Count(0); }
    public void _Count1() { Count(1); }
    public void _Count2() { Count(2); }
    public void _Count3() { Count(3); }
    public void _Mode0() { Mode(0); }
    public void _Mode1() { Mode(1); }
    public void _Mode2() { Mode(2); }
    public void _Mode3() { Mode(3); }
    public void _Slot0() { Slot(0); }
    public void _Slot1() { Slot(1); }
    public void _Slot2() { Slot(2); }
    public void _Swatch0() { Swatch(0); }
    public void _Swatch1() { Swatch(1); }
    public void _Swatch2() { Swatch(2); }
    public void _Swatch3() { Swatch(3); }
    public void _Swatch4() { Swatch(4); }
    public void _Swatch5() { Swatch(5); }
    public void _Swatch6() { Swatch(6); }
    public void _Swatch7() { Swatch(7); }
    public void _Swatch8() { Swatch(8); }
    public void _Swatch9() { Swatch(9); }
    public void _Swatch10() { Swatch(10); }
    public void _Swatch11() { Swatch(11); }
    public void _Fader0() { Drag(0); }
    public void _Fader1() { Drag(1); }
    public void _Fader2() { Drag(2); }
    public void _Fader3() { Drag(3); }
    public void _Fader4() { Drag(4); }
    public void _Fader5() { Drag(5); }
    public void _Wash0() { Wash(0); }
    public void _Wash1() { Wash(1); }
    public void _Wash2() { Wash(2); }
    public void _Wash3() { Wash(3); }
    public void _Wash4() { Wash(4); }
    public void _Wash5() { Wash(5); }
    [Header("個灯プログラマー")]
    public GameObject individualPage;
    public Text individualState, individualFocus, individualCue;
    public Text[] individualCells, individualValues, individualColumns;
    public Image[] individualChips;
    public Image[] individualKeys, individualSlots;
    public Slider[] individualFaders;
    public Button individualTake, individualRecord, individualGo;
    [System.NonSerialized] public int requestFixtureNumber, requestCell, requestValue;
    private byte[] individualDraft=new byte[238];
    private bool individualReady,individualDirty,individualLive,individualQueued,individualRedraw=true;
    private int individualNumber=1,individualBank,individualSeen=-1,individualFade=3,individualSelectedCell;
    private string individualNote="";
    private int CellBit(int index){return index==0?1:index==1?2:index==5?8:4;}
    private int CellMax(int index){return index==0 && individualFamily==3?100:index<2?180:index<5?255:100;}
    private int ReadCell(int number,int index)
    {
        if(individualFamily!=0){
            if(!HasCell(index))return 0;
            if(IsCellSet(number,index))return ensembleDraft[EnsembleOffset(number)+FamilyField(index)];
            return index==0?50:index==5?100:255;
        }
        int start=(number-1)*7;
        if((individualDraft[start]&CellBit(index))!=0)return individualDraft[start+1+index];
        return index<2?90:index<5?255:100;
    }
    private void LoadIndividual()
    {
        if(desk.outFixtureRows==null || desk.outFixtureRows.Length!=238)return;
        for(int i=0;i<238;i++)individualDraft[i]=desk.outFixtureRows[i];
        individualReady=true;individualDirty=false;individualSeen=desk.fixtureRevision;
        individualFade=desk.outPatch[6];ReadFamilyOutput();individualRedraw=true;
    }
    public void _IndividualOpen()
    {
        if(!individualPage)return;
        if(!fixtureDesk.activeSelf)_OpenFixtureDesk();
        if(executorDeck)executorDeck.SetActive(false);
        if(!individualReady || !individualDirty)LoadIndividual();
        individualPage.SetActive(true);individualRedraw=true;DrawIndividual();
    }
    public void _IndividualBack(){if(individualQueued)_IndividualFlush();individualLive=false;individualPage.SetActive(false);SyncFixtureUI();}
    public void _IndividualPads(){_IndividualBack();_ExecutorOpen();}
    public void _SelectIndividualNumber()
    {
        if(requestFixtureNumber<1 || requestFixtureNumber>EnsembleNumber())return;
        individualNumber=requestFixtureNumber;familyFocus[individualFamily]=individualNumber;individualBank=(individualNumber-1)/8;individualRedraw=true;DrawIndividual();
    }
    private void PickIndividual(int offset){requestFixtureNumber=individualBank*8+offset+1;_SelectIndividualNumber();}
    private void TurnIndividualPage(int delta){individualBank=Mathf.Clamp(individualBank+delta,0,(EnsembleNumber()-1)/8);individualRedraw=true;DrawIndividual();}
    public void _IndividualPrev(){TurnIndividualPage(-1);}
    public void _IndividualNext(){TurnIndividualPage(1);}
    private void EditedIndividual()
    {
        individualDirty=true;individualRedraw=true;proConfirm=-1;individualNote="";
        if(individualLive && !individualQueued && !desk.IsStreamDriving()){individualQueued=true;SendCustomEventDelayedSeconds(nameof(_IndividualFlush),.08f);}
        DrawIndividual();
    }
    public void _IndividualFlush(){if(!individualQueued)return;individualQueued=false;if(individualLive && !desk.IsStreamDriving())_IndividualTake();}
    public void _IndividualEncoder()
    {
        if(desk.IsStreamDriving() || requestCell<0 || requestCell>6)return;
        if(!individualReady)LoadIndividual();
        int cell=requestCell;
        individualSelectedCell=cell;
        if(cell==6){individualFade=Mathf.Clamp(requestValue,0,100);EditedIndividual();return;}
        if(!HasCell(cell))return;
        if(individualFamily!=0){SetFamilyCell(cell,requestValue);EditedIndividual();return;}
        int start=(individualNumber-1)*7,bit=CellBit(cell);
        if(bit==4 && (individualDraft[start]&4)==0){individualDraft[start+3]=255;individualDraft[start+4]=255;individualDraft[start+5]=255;}
        individualDraft[start+1+cell]=(byte)Mathf.Clamp(requestValue,0,CellMax(cell));
        individualDraft[start]=(byte)(individualDraft[start]|bit);EditedIndividual();
    }
    private void FaderIndividual(int cell){if(drawingIndividual)return;requestCell=cell;requestValue=Mathf.RoundToInt(individualFaders[cell].value);_IndividualEncoder();}
    private void PickIndividualCell(int cell){individualSelectedCell=cell;individualRedraw=true;DrawIndividual();}
    private void NudgeIndividual(int delta){requestCell=individualSelectedCell;requestValue=(requestCell==6?individualFade:ReadCell(individualNumber,requestCell))+delta;_IndividualEncoder();}
    public void _IndividualMinus(){NudgeIndividual(-1);}
    public void _IndividualPlus(){NudgeIndividual(1);}
    public void _IndividualMark(){NudgeIndividual(0);}
    public void _IndividualInherit()
    {
        if(desk.IsStreamDriving() || individualSelectedCell>=6 || !HasCell(individualSelectedCell))return;
        if(individualFamily!=0){int at=EnsembleOffset(individualNumber);ensembleDraft[at]=(byte)(ensembleDraft[at]&~FamilyBit(individualSelectedCell));EditedIndividual();return;}
        int start=(individualNumber-1)*7;
        individualDraft[start]=(byte)(individualDraft[start]&~CellBit(individualSelectedCell));EditedIndividual();
    }
    private void IndividualColour(int r,int g,int b)
    {
        if(desk.IsStreamDriving())return;
        individualSelectedCell=2;
        if(individualFamily!=0){SetFamilyCell(2,r);SetFamilyCell(3,g);SetFamilyCell(4,b);EditedIndividual();return;}
        int start=(individualNumber-1)*7;
        individualDraft[start]=(byte)(individualDraft[start]|4);
        individualDraft[start+3]=(byte)r;individualDraft[start+4]=(byte)g;individualDraft[start+5]=(byte)b;EditedIndividual();
    }
    public void _IndividualRed(){IndividualColour(255,0,0);}
    public void _IndividualBlue(){IndividualColour(0,0,255);}
    public void _IndividualAmber(){IndividualColour(255,145,35);}
    public void _IndividualMint(){IndividualColour(45,245,192);}
    public void _IndividualWhite(){IndividualColour(255,255,255);}
    public void _IndividualZero(){requestCell=5;requestValue=0;_IndividualEncoder();}
    public void _IndividualFull(){requestCell=5;requestValue=100;_IndividualEncoder();}
    private void CopyRowsToRequest(){System.Array.Copy(individualDraft,desk.requestFixtureRows,238);System.Array.Copy(ensembleDraft,desk.requestEnsembleRows,443);}
    public void _IndividualTake()
    {
        if(desk.IsStreamDriving() || !individualReady)return;
        individualQueued=false;CopyRowsToRequest();desk.requestFixtureFade=individualFade;desk._ApplyEnsembleRows();
        individualSeen=desk.fixtureRevision;ensembleSeen=desk.ensembleRevision;individualDirty=false;individualNote="出力に反映";individualRedraw=true;DrawIndividual();
    }
    public void _IndividualArm()
    {
        if(desk.IsStreamDriving())return;
        if(individualLive && individualQueued)_IndividualFlush();
        individualLive=!individualLive;individualNote=individualLive?"次の編集から出力":"下書きを編集";
        individualRedraw=true;DrawIndividual();
    }
    private void StoreIndividualDraft(bool fromSheet)
    {
        if(!individualReady || !individualDirty && !fromSheet)LoadIndividual();
        for(int i=0;i<16;i++)desk.requestProgram[i]=proDirty?proDraft[i]:desk.outProgram[i];
        for(int i=0;i<7;i++)desk.requestPatch[i]=proDirty?cuePatch[i]:desk.outPatch[i];
        if(fromSheet || individualDirty)desk.requestPatch[6]=individualFade;
        CopyRowsToRequest();desk.requestProgramSlot=proSlot;desk._StoreEnsembleDraft();
    }
    public void _IndividualStore()
    {
        if(desk.IsStreamDriving())return;
        if(desk.HasProgramSlot(proSlot) && proConfirm!=proSlot){proConfirm=proSlot;individualNote="上書きはもう一度 RECORD";individualRedraw=true;DrawIndividual();return;}
        StoreIndividualDraft(true);proConfirm=-1;individualNote="CUE "+(proSlot+1)+" に記録";individualRedraw=true;DrawIndividual();
    }
    public void _IndividualGo(){if(desk.IsStreamDriving() || !desk.HasProgramSlot(proSlot))return;individualQueued=false;_FixtureGo();individualNote="CUE "+(proSlot+1)+" を再生";individualRedraw=true;DrawIndividual();}
    private void IndividualSlot(int slot){SelectExecutor(slot);individualNote="";individualRedraw=true;DrawIndividual();}
    private string IndividualAngle(int row,int cell){return (individualDraft[row]&CellBit(cell))!=0?(individualDraft[row+cell+1]-90)+"°":"·";}
    private void DrawIndividual()
    {
        if(!individualPage || !individualPage.activeSelf || !desk || desk.outFixtureRows==null)return;
        bool locked=desk.IsStreamDriving();
        if(locked){individualLive=false;individualQueued=false;}
        if(!individualDirty && (!individualReady || individualSeen!=desk.fixtureRevision || ensembleSeen!=desk.ensembleRevision || individualFade!=desk.outPatch[6]))LoadIndividual();
        int occupied=0,marked=0;
        for(int i=0;i<8;i++)if(desk.HasProgramSlot(i))occupied|=1<<i;
        if(individualPreviousOccupied!=occupied || individualWasLocked!=locked){individualRedraw=true;individualPreviousOccupied=occupied;individualWasLocked=locked;}
        if(!individualRedraw)return;individualRedraw=false;drawingIndividual=true;
        Color dark=new Color32(43,57,72,255),active=new Color32(17,101,93,255);
        DrawFamilyControls(locked,active,dark);
        for(int i=0;i<34;i++)if(individualDraft[i*7]!=0)marked++;
        for(int f=1;f<=3;f++)for(int n=0;n<EnsembleChannels.Count(f);n++)if(ensembleDraft[EnsembleChannels.Offset(f,n)]!=0)marked++;
        for(int i=0;i<8;i++)
        {
            int n=individualBank*8+i+1;individualKeys[i].gameObject.SetActive(n<=EnsembleNumber());
            if(n<=EnsembleNumber())
            {
                bool rgb=IsCellSet(n,2),inc=EnsembleChannels.Included(ensembleDraft,individualFamily,n-1);
                individualCells[i].text=DisplayAddress(n);
                individualColumns[i*4].text=individualFamily==0?IndividualAngle((n-1)*7,0):individualFamily==3?(IsCellSet(n,0)?ReadCell(n,0)+"%":"·"):ZoneText(n);
                individualColumns[i*4+1].text=individualFamily==0?IndividualAngle((n-1)*7,1):(inc?"内":"外");
                individualColumns[i*4+2].text=rgb?ReadCell(n,2)+"/"+ReadCell(n,3)+"/"+ReadCell(n,4):"·";
                individualColumns[i*4+3].text=IsCellSet(n,5)?ReadCell(n,5)+"%":"·";
                individualChips[i].enabled=rgb;
                if(rgb)individualChips[i].color=new Color32((byte)ReadCell(n,2),(byte)ReadCell(n,3),(byte)ReadCell(n,4),255);
                individualKeys[i].color=n==individualNumber?active:dark;
            }
            individualSlots[i].color=i==proSlot?active:(occupied&(1<<i))!=0?(Color)new Color32(84,73,50,255):dark;
        }
        for(int i=0;i<7;i++)
        {
            bool shown=HasCell(i);
            if(encoderNames!=null && encoderNames.Length==7)encoderNames[i].transform.parent.gameObject.SetActive(shown);
            individualFaders[i].gameObject.SetActive(shown);individualValues[i].gameObject.SetActive(shown);
            if(!shown)continue;
            individualFaders[i].maxValue=CellMax(i);
            int v=i==6?individualFade:ReadCell(individualNumber,i);
            individualFaders[i].SetValueWithoutNotify(v);individualFaders[i].interactable=!locked;
            string unit=i==6?(v/10)+"."+(v%10)+" s":i<2 && individualFamily==0?(v-90)+"°":i==5 || i==0?v+"%":""+v;
            bool set=IsCellSet(individualNumber,i);
            individualValues[i].text=(individualSelectedCell==i?"› ":"")+(set?"":"· ")+unit;
        }
        individualState.text=locked?"配信を受信中":(individualLive?"LIVE   編集を出力":"BLIND   下書き")+(individualDirty?"   • 未反映":"");
        individualFocus.text=DisplayAddress(individualNumber)+"    /    "+ZoneText(individualNumber);
        individualCue.text="CUE  "+(proSlot+1)+"    /    個灯値 "+marked+"灯     "+individualNote;
        individualRecord.interactable=!locked;individualTake.interactable=!locked;individualGo.interactable=!locked && desk.HasProgramSlot(proSlot);drawingIndividual=false;
    }
    private int individualPreviousOccupied=-1;
    private bool individualWasLocked;
    public void _IndividualRow0(){PickIndividual(0);}
    public void _IndividualSlot0(){IndividualSlot(0);}
    public void _IndividualFader0(){FaderIndividual(0);}
    public void _IndividualCell0(){PickIndividualCell(0);}
    public void _IndividualRow1(){PickIndividual(1);}
    public void _IndividualSlot1(){IndividualSlot(1);}
    public void _IndividualFader1(){FaderIndividual(1);}
    public void _IndividualCell1(){PickIndividualCell(1);}
    public void _IndividualRow2(){PickIndividual(2);}
    public void _IndividualSlot2(){IndividualSlot(2);}
    public void _IndividualFader2(){FaderIndividual(2);}
    public void _IndividualCell2(){PickIndividualCell(2);}
    public void _IndividualRow3(){PickIndividual(3);}
    public void _IndividualSlot3(){IndividualSlot(3);}
    public void _IndividualFader3(){FaderIndividual(3);}
    public void _IndividualCell3(){PickIndividualCell(3);}
    public void _IndividualRow4(){PickIndividual(4);}
    public void _IndividualSlot4(){IndividualSlot(4);}
    public void _IndividualFader4(){FaderIndividual(4);}
    public void _IndividualCell4(){PickIndividualCell(4);}
    public void _IndividualRow5(){PickIndividual(5);}
    public void _IndividualSlot5(){IndividualSlot(5);}
    public void _IndividualFader5(){FaderIndividual(5);}
    public void _IndividualCell5(){PickIndividualCell(5);}
    public void _IndividualRow6(){PickIndividual(6);}
    public void _IndividualSlot6(){IndividualSlot(6);}
    public void _IndividualFader6(){FaderIndividual(6);}
    public void _IndividualCell6(){PickIndividualCell(6);}
    public void _IndividualRow7(){PickIndividual(7);}
    public void _IndividualSlot7(){IndividualSlot(7);}

    [Header("灯種とグループ")]
    public GameObject groupEncoders, singleEncoders;
    public Image[] familyKeys, ensemblePages;
    public Button ensemblePrev, ensembleNext;
    public Text ensembleRange;
    public Text[] ensembleHeadings, encoderNames, groupValues, knobNames;
    public Text groupModeName, memberName, groupScope, familyHint;
    public RectTransform[] knobNeedles;
    public Slider[] groupKnobs;
    [System.NonSerialized] public int requestFamily, requestGroupControl;
    private int individualFamily,ensembleSeen=-1;
    private byte[] ensembleDraft=new byte[443];
    private int[] familyFocus={1,1,1,1};
    private bool groupMode, drawingIndividual;
    private string[] familyTitles={"ムービング","ウォッシュ","バー","レーザー"};
    private string[] familyPrefix={"M","W","B","L"};
    private string[] widthTitles={"軌道の振幅","照射幅","発光線幅","扇の開度"};
    private int EnsembleNumber(){return EnsembleChannels.Count(individualFamily);}
    private bool HasCell(int index)
    {
        if(index==6)return true;
        return individualFamily==0 || index>=2 || (index==0 && individualFamily==3);
    }
    private int FamilyBit(int i){return i==0?4:i==5?2:1;}
    private int FamilyField(int i){return i==0?5:i==5?4:i-1;}
    private int EnsembleOffset(int n){return EnsembleChannels.Offset(individualFamily,n-1);}
    private bool IsCellSet(int n,int cell)
    {
        if(cell==6)return true;
        if(!HasCell(cell))return false;
        if(individualFamily==0)return (individualDraft[(n-1)*7]&CellBit(cell))!=0;
        return (ensembleDraft[EnsembleOffset(n)]&FamilyBit(cell))!=0;
    }
    private string DisplayAddress(int n){return familyPrefix[individualFamily]+(n<10?"0":"")+n;}
    public void _SelectEnsembleFamily()
    {
        if(requestFamily<0 || requestFamily>3)return;
        individualFamily=requestFamily;individualNumber=familyFocus[individualFamily];individualBank=(individualNumber-1)/8;
        individualSelectedCell=individualFamily==0 || individualFamily==3?0:5;
        individualRedraw=true;DrawIndividual();
    }
    private void SetFamilyView(int f){requestFamily=f;_SelectEnsembleFamily();}
    private void BankJump(int i){if(i*8>=EnsembleNumber())return;individualBank=i;individualRedraw=true;DrawIndividual();}
    public void _EnsemblePage0(){BankJump(0);}
    public void _EnsemblePage1(){BankJump(1);}
    public void _EnsemblePage2(){BankJump(2);}
    public void _EnsemblePage3(){BankJump(3);}
    public void _EnsemblePage4(){BankJump(4);}
    public void _EnsemblePage5(){BankJump(5);}
    public void _EnsemblePage6(){BankJump(6);}
    public void _EnsemblePage7(){BankJump(7);}
    public void _EnsemblePage8(){BankJump(8);}
    public void _EnsembleMover(){SetFamilyView(0);}
    public void _EnsembleWash(){SetFamilyView(1);}
    public void _EnsembleBar(){SetFamilyView(2);}
    public void _EnsembleLaser(){SetFamilyView(3);}
    public void _EnsembleGroup(){groupMode=!groupMode;individualRedraw=true;DrawIndividual();}
    private void ReadFamilyOutput()
    {
        if(desk.outEnsembleRows!=null && desk.outEnsembleRows.Length==443){
            System.Array.Copy(desk.outEnsembleRows,ensembleDraft,443);ensembleSeen=desk.ensembleRevision;
        }
    }
    private void SetFamilyCell(int cell,int value)
    {
        int start=EnsembleOffset(individualNumber),bit=FamilyBit(cell);
        if(bit==1 && (ensembleDraft[start]&1)==0){ensembleDraft[start+1]=255;ensembleDraft[start+2]=255;ensembleDraft[start+3]=255;}
        ensembleDraft[start+FamilyField(cell)]=(byte)Mathf.Clamp(value,0,CellMax(cell));
        ensembleDraft[start]=(byte)(ensembleDraft[start]|bit);
    }
    private int DefaultGroup(int i){return i==0?120:100;}
    private int GroupValue(int i)
    {
        int at=EnsembleChannels.Group(individualFamily);
        return (ensembleDraft[at]&(1<<i))!=0?ensembleDraft[at+1+i]:DefaultGroup(i);
    }
    public void _EnsembleWriteGroup()
    {
        if(desk.IsStreamDriving() || requestGroupControl<0 || requestGroupControl>2)return;
        if(!individualReady)LoadIndividual();
        int i=requestGroupControl,start=EnsembleChannels.Group(individualFamily),value=Mathf.Clamp(requestValue,0,i==0?240:200);
        ensembleDraft[start+1+i]=(byte)value;
        if(value==DefaultGroup(i))ensembleDraft[start]=(byte)(ensembleDraft[start]&~(1<<i));
        else ensembleDraft[start]=(byte)(ensembleDraft[start]|(1<<i));
        EditedIndividual();
    }
    private void GroupDrag(int i){requestGroupControl=i;requestValue=Mathf.RoundToInt(groupKnobs[i].value);_EnsembleWriteGroup();}
    private void GroupStep(int i,int delta){requestGroupControl=i;requestValue=GroupValue(i)+delta;_EnsembleWriteGroup();}
    private void GroupReset(int i){requestGroupControl=i;requestValue=DefaultGroup(i);_EnsembleWriteGroup();}
    private int Ordinal(int n){return EnsembleChannels.Ordinal(individualFamily,n-1);}
    private void SetMember(int n,bool include)
    {
        int address=Ordinal(n),at=EnsembleChannels.Membership+address/8,bit=1<<(address%8);
        if(include)ensembleDraft[at]=(byte)(ensembleDraft[at]&~bit);else ensembleDraft[at]=(byte)(ensembleDraft[at]|bit);
    }
    public void _EnsembleMember()
    {
        if(desk.IsStreamDriving())return;
        SetMember(individualNumber,!EnsembleChannels.Included(ensembleDraft,individualFamily,individualNumber-1));EditedIndividual();
    }
    private void Members(bool include)
    {
        if(desk.IsStreamDriving())return;
        for(int n=1;n<=EnsembleNumber();n++)SetMember(n,include);
        EditedIndividual();
    }
    public void _EnsembleIncludeAll(){Members(true);}
    public void _EnsembleExcludeAll(){Members(false);}
    private string ZoneText(int n)
    {
        if(individualFamily==0)return n<=6?"舞台":n<=18?"補助トラス":"後方トラス";
        if(individualFamily==1)return n<=24?"舞台":n<=36?"アリーナ":n<=52?"天吊り":n<=64?"客席壁":"VRSL";
        if(individualFamily==2)return n<=8?"フロント":"ウイング";
        return n==1?"スキャナー 1":"スキャナー 2";
    }
    private void DrawFamilyControls(bool locked,Color on,Color off)
    {
        if(!groupEncoders)return;
        int pages=(EnsembleNumber()+7)/8;
        ensemblePrev.gameObject.SetActive(pages>1);ensembleNext.gameObject.SetActive(pages>1);
        ensemblePrev.interactable=individualBank>0;ensembleNext.interactable=individualBank+1<pages;
        ensembleRange.gameObject.SetActive(pages==1);
        if(pages==1)ensembleRange.text=DisplayAddress(1)+" – "+DisplayAddress(EnsembleNumber())+"    /    "+EnsembleNumber()+"灯";
        for(int i=0;i<9;i++){ensemblePages[i].gameObject.SetActive(pages>1 && i<pages);ensemblePages[i].color=i==individualBank?on:off;}
        for(int f=0;f<4;f++)familyKeys[f].color=f==individualFamily?on:off;
        groupModeName.text=groupMode?"個灯の属性へ":"グループノブへ";
        bool member=EnsembleChannels.Included(ensembleDraft,individualFamily,individualNumber-1);
        memberName.text=DisplayAddress(individualNumber)+(member?"   グループ内 ✓":"   グループ外");
        ensembleHeadings[0].text=individualFamily==0?"PAN":individualFamily==3?"開度":"位置";
        ensembleHeadings[1].text=individualFamily==0?"TILT":"所属";
        groupEncoders.SetActive(groupMode);singleEncoders.SetActive(!groupMode);
        if(groupMode){
            int count=0;for(int n=0;n<EnsembleNumber();n++)if(EnsembleChannels.Included(ensembleDraft,individualFamily,n))count++;
            groupScope.text=familyTitles[individualFamily]+" グループ     "+count+" / "+EnsembleNumber()+"灯";
            knobNames[2].text=widthTitles[individualFamily];
            for(int i=0;i<3;i++){
                int v=GroupValue(i),limit=i==0?240:200;
                groupKnobs[i].SetValueWithoutNotify(v);groupKnobs[i].interactable=!locked;
                int degrees=Mathf.RoundToInt((v-120)*1.5f);
                groupValues[i].text=i==0?(degrees>0?"+":"")+degrees+"°":v+"%";
                knobNeedles[i].localRotation=Quaternion.Euler(0f,0f,135f-270f*v/limit);
            }
        }else{
            encoderNames[0].text=individualFamily==3?"開度":"PAN";
            familyHint.gameObject.SetActive(individualFamily==1 || individualFamily==2);
            familyHint.text=individualFamily==1?"発光色・光量は個灯、照射幅はグループノブで調整":"発光色・光量はバー1本ごと、線幅はグループノブで調整";
        }
    }
    public void _GroupKnob0(){GroupDrag(0);}
    public void _GroupMinus0(){GroupStep(0,-1);}
    public void _GroupPlus0(){GroupStep(0,1);}
    public void _GroupReset0(){GroupReset(0);}
    public void _GroupKnob1(){GroupDrag(1);}
    public void _GroupMinus1(){GroupStep(1,-1);}
    public void _GroupPlus1(){GroupStep(1,1);}
    public void _GroupReset1(){GroupReset(1);}
    public void _GroupKnob2(){GroupDrag(2);}
    public void _GroupMinus2(){GroupStep(2,-1);}
    public void _GroupPlus2(){GroupStep(2,1);}
    public void _GroupReset2(){GroupReset(2);}
}
