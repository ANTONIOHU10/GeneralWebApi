namespace GeneralWebApi.Application.Services.Assistant;

/// <summary>
/// Words without a meaning of their own, which a search by words must not count: the lists of the
/// Snowball project (BSD license, snowballstem.org) for English and Italian, split at the apostrophe
/// </summary>
public static class StopWords
{
    private static readonly HashSet<string> All = """
        i me my myself we our ours ourselves you your yours yourself yourselves he him his himself she her hers herself it its
        itself they them their theirs themselves what which who whom this that these those am is are was were be been being have
        has had having do does did doing would should could ought m re s ve d ll isn t aren wasn weren hasn haven hadn doesn don
        didn won wouldn shan shouldn can cannot couldn mustn let here there when where why how a an the and but if or because as
        until while of at by for with about against between into through during before after above below to from up down in out
        on off over under again further then once all any both each few more most other some such no nor not only own same so
        than too very
        ad al allo ai agli agl alla alle con col coi da dal dallo dai dagli dall dagl dalla dalle di del dello dei degli dell
        degl della delle nel nello nei negli nell negl nella nelle su sul sullo sui sugli sull sugl sulla sulle per tra contro
        io tu lui lei noi voi loro mio mia miei mie tuo tua tuoi tue suo sua suoi sue nostro nostra nostri nostre vostro vostra
        vostri vostre mi ti ci vi lo la li le gli ne il un uno una ma ed se perché anche come dov dove che chi cui non più quale
        quanto quanti quanta quante quello quelli quella quelle questo questi questa queste si tutto tutti c e l o ho hai ha
        abbiamo avete hanno abbia abbiate abbiano avrò avrai avrà avremo avrete avranno avrei avresti avrebbe avremmo avreste
        avrebbero avevo avevi aveva avevamo avevate avevano ebbi avesti ebbe avemmo aveste ebbero avessi avesse avessimo
        avessero avendo avuto avuta avuti avute sono sei è siamo siete sia siate siano sarò sarai sarà saremo sarete saranno
        sarei saresti sarebbe saremmo sareste sarebbero ero eri era eravamo eravate erano fui fosti fu fummo foste furono fossi
        fosse fossimo fossero essendo faccio fai facciamo fanno faccia facciate facciano farò farai farà faremo farete faranno
        farei faresti farebbe faremmo fareste farebbero facevo facevi faceva facevamo facevate facevano feci facesti fece
        facemmo faceste fecero facessi facesse facessimo facessero facendo sto stai sta stiamo stanno stia stiate stiano starò
        starai starà staremo starete staranno starei staresti starebbe staremmo stareste starebbero stavo stavi stava stavamo
        stavate stavano stetti stesti stette stemmo steste stettero stessi stesse stessimo stessero stando
        """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToHashSet();

    public static bool Contains(string word) => All.Contains(word);
}
