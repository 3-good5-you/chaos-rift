namespace PoC.Game.UI;

/// The strongest colour of every card's picture, for the main menu's sky: the letter at a card's index is one of 24 hues (a = red, b = orange ...),
/// a dot = no picture. Written by tools/regular_map/sky.py, not by hand.
static class SkyHues
{
    public static float Of(int idx) => idx >= 0 && idx < All.Length && All[idx] != '.' ? (All[idx] - 'a' + 0.5f) / 24 : 0.58f;

    const string All =
        ".bqaamnmabxnocwkxxnqbxxmnnqxnxbddaaknbwnqnaaomnnwgbwcopnnbhnalaabbfbbnknbqnaonxnqcncaonxpwudnbwqbaaeijoxdonanneonbnmrwnnbnjqaqunaakvmwhxcraubnatnaxajdnobdnbmkwdbasonnnmofbpbawjambxonotpwaaboejbrndiaca"
        + "xlvnabgcnpjaablnamnkuaqvokxcnlnhrqkawaxbcrppnaaobxbnojnnpdpbwjqnkpnobpbwnaabnnbbxnxuocobaabxdcbanxbacnbjabkabwiantnlnqoanaapjppnnsqanmijmbmabandlqnnuqadwjnnabtnahabpbamawgbbbbgacvgocbnbcoabccncecbaajm"
        + "mudqnloanqocbqnbaqnnwnmxnafcwcppabdtbxfnjnnjnavobnanxhngcbacnbsjlqnoqnmjnoobemmbcqpqecxgxbjoadnlnbtoqbnwbaccnhpqnaxqcaawjooxbccmcjhdxnbjcoknnqmcnbmfxmboncmaabanxambspncxaxonkaapcnsaxbmoaadbonrbxojllaa"
        + "oxabobqnodbmnnoabjxnpbmubnampejkobbanmlopcrcxaoubnbpanpglnarxbklpaaanlsqaonjbocgahmwnbnlcnbbwdnwxbadrnnbbucubqpdwaodnbckwqmcqnxbxjmxwbombccbacbnqwmjpbmnwhpcdtcnajpbbqccacxnwqblmmmkgkjqbncgjoaxnbkrkabc"
        + "xnmpppcconnnxnnanngnaianbbbanbwbonmcbbvnkenmnjwfflxndpmabdbbabbbrbnnaoncabncaonrjmonnapkbdndxqxmsdbawnapnnjlcccnnxbdkcxvacaanwqbpobaajnocmracnnjanonapnbkdbuvndabwabaxmodmdomvbhodxaalolondbaxfaabxwmanb"
        + "nruwnpwdwvndgbamdnolradbolnnbabjapaomcknoqqeancdbpnamxbbcbmnxnmnnakcbnannunpmrmcanxqaxacovoakawaormpxamjcnc.nabfmor....................................................................................."
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "bbwcspiwodnncbbbaqmoabcamnewqucaebdnnoccaocboabdotobdnrbabadwanrrrdabskaqoovcwucxcbunagmnbeaqpdpqrxnaxctowodmsbnsscbpbdawnpdgabnakqturwfcpaaqquaaobdbginabboaqoxsnqnmrlnlqomojxbxoxbraxsbcoblanbcoanoecc"
        + "bbokxanvicomxbonaxqqcccabobbqanmonbujabbnacbaacoqbqaqqnicccbnobaocgnpcpbnxxodcbaalsnnbrbcubaaomdmoadnbacmrcxrlakdmcdhdshbbrelomaowbfcjpobnxxbbpcplkaocmoklcpwxcnbbbsbnnqalcnuwwcbnaabckxnmowvqbsbfcnwbcb"
        + "mcoomarbnaoqmombcxbnnb.ooxaanqoiakxcc.homdqjbascrbnbocbhanarmobcnacavdnanammncdxboaxnxnvlsuvxxxrroboccbabbbcblbxcsndcoonpqqecrtdxbdbonsmmxbbabbspabsmbxsnannnaqddbdbpccnnbacdbavpncedcaxbaprxronnbcccnno"
        + "ocongwbndowqnnawdjdcmbaxcqbnoqajappapploxnwdubaecankw.cwdoowwwcbdbanaoannnkkcccaqaqrxnnnwkcnwabnbbplfbaoencbcbbrqmcbobabcbbjcembcanonbqanfwpnxvqvqopprbaonmbbblobdoknnpcanbcnkpsbpxodwnrbaqboanuxbmmcnbb"
        + "abcdqrbdbcbobbaowoblrokoobtbponaxbxmbcmndcoddcnccpnbbbbdpjabxpbnekopcorqcpcm.cpotcoaaspcunsfrjbbcbdonmbmoocmtbdbodcuqbtavopa.bqodcbbpocbwncrdoxococsxxocnlbmabol.oaoaxacixootnccopbcpobfnfmbdcdpbtoqoaaa"
        + "tqmbpcqcoodcdocbnqwmcooojcwocdomceruocpanbbaldwxodkro.tbbnowrbdqoacdoacbxbbdcpnbwbcbcbkkqancawbdwqocncoqccobcrbbabbopnuabccambgqqinbvcbnailbbcobmldqnccnepboab.ooncqboppovxrgnkxlavtwaopcmpchbowcwcwvbdc"
        + "nccobxdoxdcnmbnawcageajmbbbxncmmavonxwbakxbdsbvavnbibbcnmbnno...c......................................................................................................................................."
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "........................................................................................................................................................................................................"
        + "bcwhnnobqbfbomabwabvwvbxxpaocabanbbcwnbbgqkqxajbbxbckbbabccnnmdccwmvxcnaxnconcbbqbbqabaraacbqcvcnumcbwxbaaancanbpctaaeqoasaaoopndlacobaoxcnabbvabtapnxbtbwnbobbgaanbbpapbbbrncbobpbaccaxqjacaaqdcqbtabox"
        + "mgncpuaolabnncxbbnclabbqxonmkawcabmnlblwaxcbbcxdcacslbncxmnocbnciahbnqcnpbbnamcaacccdoacoddmoxaobcbcmmrlccxoobaamskbotbbxxwmbdobhmqaccafbacqbgcvbbabocnibotowdfdwonmpccplbnbbwbavcubbbncbxmnxacncnnnbnbb"
        + "ccaabmalacroobccoxccbbacoccbboaapcaccoxccccbcobrobccuaccxcwnblnmcblcvaooobnsewpabsnrnrdscaparbsbtbcboqwmmbnoxoccxddqqaxpbnbnicpcxmxxabkoxncdxdommnbaamvtrcmcbblhbbccbbabpmloxccamdambmpaanaalnqowlscdwbc"
        + "wckadnbnbqqnbbapqxmbogbqpcaccaeaqoabpbcrojbrapbqbbfoolcnbmdcpbbxcsadcdsraccqcknqobobnlbcqccrkaonkmolroaonqcbbaabcxqcsarcomnixqfcbbcdjmqacamaaiostbbcacodnxpnrcnabcboncnkapooocogbdrbnnqobcacqnmbbcoocnpw"
        + "bcbdcoxaojnccaafxcawcodfjnackccoaqbpbnncbwbbccobanncqabocomrmancabnnbnbdapcbnmwlbbwsubtbqcjqbamrbcxqmcbcpnrobumcbobbbacgabakakaacnanxbboctrodqpcbponpxxqclctocebwdxpxdbddoqapmbonbnpctdcbbkibdcolpocpopn"
        + "osblccxoplpgjmrbbbdnpqqocxoqncm";
}
