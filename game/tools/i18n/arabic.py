"""Arabic grammar round ATK / DEF / LP (2026-12-24). The raw translations keep the three as English labels; once they are written
out, the words beside them must agree: "ATK الخاص به" -> "هجومه", "LP الخاصة بك" -> "نقاط حياتك", "ATK الأصلي" -> "الهجوم الأصلي",
"500 LP" -> "500 من نقاط الحياة". Used by abbrev.py before the labels are written out (the 3.0 texts have their own rules in
expansion/merge.py). Self-check: python -X utf8 arabic.py"""
import re

END = "(?![\u0621-\u064a])"


def grammar(s, a="ATK", d="DEF", lp="LP"):
    """a / d / lp: the labels as they stand in the text (the Arabic words for a text that was already written out)."""
    S = f"(?<!ل)(?:{a}|{d})" if a != "ATK" else f"(?:{a}|{d})"
    w = {a: "هجوم", d: "دفاع"}
    own = lambda x, h: w[x] + "ه" + ("ا" if h else "")
    owner = f"(?:الخاص\\w* ب|ل)ه(ا?){END}"
    R = [
        ("نقاط الحياة", lp), (rf"نقاط {lp}", lp),
        (r"يمكنك استدعاء استدعاءً خاصًا", "يمكنك أن تستدعي استدعاءً خاصًا"),
        (rf" و ({S})", r" و\1"),
        # the verb agrees with الهجوم / الدفاع (masculine)
        *[(rf"(?<![A-Za-z\u0621-\u064a])(و?){f} (?={S})", rf"\1{m} ") for f, m in (
            ("تصبح", "يصبح"), ("تكون", "يكون"), ("كانت", "كان"), ("أصبحت", "أصبح"), ("تزداد", "يزداد"), ("تنخفض", "ينخفض"),
            ("خُفّضت", "خُفّض"))],
        (rf"({S}) تساوي", r"\1 يساوي"), (rf"أقل من أو تساوي (?={S})", "أقل من أو يساوي "),
        # both, then one, with an owner
        (rf"({S})( و|/)({S}) الأصلي(ان|ين|ة) {owner}", lambda m: f"{own(m[1], m[5])}{m[2]}{own(m[3], m[5])} الأصلي{'ين' if m[4] == 'ة' else m[4]}"),
        (rf"({S})( و|/)({S}) {owner}", lambda m: own(m[1], m[4]) + m[2] + own(m[3], m[4])),
        (rf"({S})( و|/)({S}) الأصلي(ان|ين|ة)", lambda m: f"ال{w[m[1]]}{m[2]}ال{w[m[3]]} الأصلي{'ين' if m[4] == 'ة' else m[4]}"),
        (rf"({S}) (الأصلي|الحالي)ة? {owner}", lambda m: f"{own(m[1], m[3])} {m[2]}"),
        (rf"({S}) {owner}", lambda m: own(m[1], m[2])),
        (rf"({S}) (الأصلي|الحالي)ة?{END}", lambda m: f"ال{w[m[1]]} {m[2]}"),
        # "the ATK of": construct
        (rf"(?<!\d )(?<!أعلى )({S}) ل(?=وحش )", r"\1 "), (rf"(زد|زِد|جعل) ({S}) لـ ?(?=\d|$)", r"\1 \2 "),
        (rf"({S}(?:(?: و|/){S})?) لل(?=وحش)", r"\1 ال"), (rf"({S}(?:(?: و|/){S})?) ل(?=هذه |ذلك |جميع )", r"\1 "),
        # an amount gained or lost
        (rf"(?<=[\u0621-\u064a] )({S})/({S}) (?=مساويًا)", lambda m: f"{w[m[1]]}ًا/{w[m[2]]}ًا "),
        (rf"(تكسب|يكسب|تكتسب|يكتسب|يخسر|تخسر)((?: هذه البطاقة)?) ({S})/({S}) (?=يساوي)", lambda m: f"{m[1]}{m[2]} {w[m[3]]}ًا/{w[m[4]]}ًا "),
        (rf"(تكسب|يكسب|تكتسب|يكتسب|يخسر|تخسر)((?: هذه البطاقة)?) ({S}) (?=يساوي|مساويًا)", lambda m: f"{m[1]}{m[2]} {w[m[3]]}ًا "),
        (rf"(?<=[\u0621-\u064a] )({S}) (?=مساويًا)", lambda m: f"{w[m[1]]}ًا "), (rf"({S}) (?=الذي |التي )", lambda m: f"ال{w[m[1]]} "),
        # LP
        (rf"{lp} الخاصة ب(ك|ه){END}", r"نقاط حيات\1"), (rf"{lp} (?:الخاصة بـ?)?(?=خصم|الخصم|متحكّم)", "نقاط حياة "),
        (rf"{lp} (?=مساوية|تساوي|بمقدار)", "نقاط حياة "), (rf"{lp} يساوي", "نقاط حياة تساوي"),
        (rf"(?<![\d.,])([1-9]\d*) {lp}(?![A-Za-z\u0621-\u064a])", r"\1 من نقاط الحياة"),
        # "لـ ATK" / "بـ LP" are one word once written out
        (r"لـ ال(?=هجوم|دفاع)", "لل"), (rf"(ب|ل)ـ (?={S}|{lp}|هجوم|دفاع|نقاط حياة)", r"\1"),
    ]
    for p, r in R: s = re.sub(p, r, s)
    return s


if __name__ == "__main__":
    for a, b in (("يزداد ATK الخاص به وينقص DEF الخاصة بها", "يزداد هجومه وينقص دفاعها"), ("ادفع نصف LP الخاصة بك", "ادفع نصف نقاط حياتك"),
                 ("زِد نقاط LP الخاصة بك", "زِد نقاط حياتك"), ("ضررًا يساوي ATK الأصلي لذلك الوحش", "ضررًا يساوي الهجوم الأصلي لذلك الوحش"),
                 ("تصبح ATK وDEF الأصلية له 0", "يصبح هجومه ودفاعه الأصليين 0"), ("ادفع 500 LP؛", "ادفع 500 من نقاط الحياة؛"), ("إلى 0 LP", "إلى 0 LP"),
                 ("ضرر بـ LP الخصم", "ضرر بنقاط حياة الخصم"), ("يكسب 500 ATK", "يكسب 500 ATK"), ("مساويًا لـ ATK الأصلي للوحش", "مساويًا للهجوم الأصلي للوحش")):
        assert grammar(a) == b, (a, grammar(a), b)
    print("ok")
