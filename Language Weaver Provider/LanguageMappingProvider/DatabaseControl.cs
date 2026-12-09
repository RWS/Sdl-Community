using LanguageMappingProvider;
using Sdl.Core.Globalization;
using System.Collections.Generic;

namespace LanguageWeaverProvider.LanguageMappingProvider;

public static class DatabaseControl
{
    public static LanguageMappingDatabase InitializeDatabase()
    {
        return new LanguageMappingDatabase(Constants.DatabaseName, GetLanguageCodes(), GetPreviousLanguageCodes());
    }

    public static List<LanguageMapping> GetLanguageCodes()
    {
        var table = @"Afrikaans 	afr 	af
Albanian 	alb 	sq
Amharic 	amh 	am
Arabic 	ara 	ar
Arabic (Arabizi) 	are 	ar-arabizi
Armenian 	arm 	hy
Azerbaijani 	aze 	az
Basque 	baq 	eu
Belarusian 	bel 	be
Bengali 	ben 	bn
Bihari 	bih 	bh
Bosnian 	bos 	bs
Bulgarian 	bul 	bg
Burmese 	bur 	my
Catalan 	cat 	ca
Cebuano 	ceb 	ceb
Cherokee 	chr 	chr
Chinese (Simplified) 	chi 	zh-Hans
Chinese (Traditional) 	cht 	zh-Hant
Croatian 	hrv 	hr
Czech 	cze 	cs
Danish 	dan 	da
Dari 	fad 	prs-AF
Dutch 	dut 	nl
English 	eng 	en
English (United Kingdom) 	ene 	en-GB
Estonian 	est 	et
Filipino 	fil 	fil
Finnish 	fin 	fi
Flemish 	nlf 	nl-BE
French 	fra 	fr
French (Canadian) 	frc 	fr-CA
Galician 	glg 	gl
Ganda 	lug 	lg
Georgian 	geo 	ka
German 	ger 	de
Greek 	gre 	el
Gujarati 	guj 	gu
Haitian Creole 	hat 	ht
Hausa 	hau 	ha
Hebrew 	heb 	he
Hindi 	hin 	hi
Hmong 	hmn 	hmn
Hungarian 	hun 	hu
Icelandic 	ice 	is
Indonesian 	ind 	id
Inuktitut 	iku 	iu
Irish 	gle 	ga
Italian 	ita 	it
Japanese 	jpn 	ja
Javanese 	jav 	jv
Kannada 	kan 	kn
Khmer 	khm 	km
Kinyarwanda 	kin 	rw
Korean 	kor 	ko
Kurdish 	kur 	ku
Latvian 	lav 	lv
Limbu 	lif 	lif
Lithuanian 	lit 	lt
Macedonian 	mac 	mk
Malay 	may 	ms
Malayalam 	mal 	ml
Maltese 	mlt 	mt
Marathi 	mar 	mr
Nepali 	nep 	ne
Norwegian 	nor 	no
Oriya 	ori 	or
Ossetian 	oss 	os
Panjabi 	pan 	pa
Pashto 	pus 	ps
Persian 	per 	fa
Polish 	pol 	pl
Portuguese 	por 	pt
Portuguese (Brazil) 	ptb 	pt-BR
Portuguese (Portugal) 	ptp 	pt-PT
Romanian 	rum 	ro
Russian 	rus 	ru
Serbian 	srp 	sr
Serbian (Cyrillic) 	src 	sr-Cyrl
Slovak 	slo 	sk
Slovenian 	slv 	sl
Somali 	som 	so
Spanish 	spa 	es
Spanish (Latin America) 	esl 	es-419
Spanish (Argentina) 	esa 	es-AR
Spanish (Bolivia) 	esb 	es-BO
Spanish (Chile) 	esi 	es-CL
Spanish (Colombia) 	esc 	es-CO
Spanish (Costa Rica) 	esj 	es-CR
Spanish (Dominican Republic) 	esd 	es-DO
Spanish (Ecuador) 	ese 	es-EC
Spanish (El Salvador) 	eso 	es-SV
Spanish (Guatemala) 	esg 	es-GT
Spanish (Honduras) 	esh 	es-HN
Spanish (Nicaragua) 	esn 	es-NI
Spanish (Panama) 	esp 	es-PA
Spanish (Paraguay) 	esy 	es-PY
Spanish (Peru) 	esr 	es-PE
Spanish (Puerto Rico) 	esw 	es-PR
Spanish (Spain) 	ess 	es-ES
Spanish (Uruguay) 	esu 	es-UY
Spanish (United States) 	esq 	es-US
Spanish (Venezuela) 	esv 	es-VE
Spanish (Mexico) 	esm 	es-MX
Sundanese 	sun 	su
Swahili 	swa 	sw
Swedish 	swe 	sv
Syriac 	syr 	syr
Tagalog 	tgl 	tl
Tajik 	tgk 	tg
Tamil 	tam 	ta
Telugu 	tel 	te
Thai 	tha 	th
Turkish 	tur 	tr
Ukrainian 	ukr 	uk
Urdu 	urd 	ur
Uzbek 	uzb 	uz
Vietnamese 	vie 	vi
Welsh 	wel 	cy
Yiddish 	yid 	yi";
        return GetLanguageCodes(table, withTradosCode: true);
    }

    private static List<LanguageMapping> GetPreviousLanguageCodes()
    {
        var table = @"Afrikaans 	afr 	af
Albanian 	alb 	sq
Amharic 	amh 	am
Arabic 	ara 	ar
Arabic (Arabizi) 	arz 	ar-arabizi
Armenian 	arm 	hy
Azerbaijani 	aze 	az
Basque 	baq 	eu
Belarusian 	bel 	be
Bengali 	ben 	bn
Bihari 	bih 	bh
Bulgarian 	bul 	bg
Burmese 	bur 	my
Catalan 	cat 	ca
Cebuano 	ceb 	ceb
Cherokee 	chr 	chr
Chinese (Simplified Han, Hong Kong SAR) 	chi 	zh-Hans-HK
Chinese (Simplified Han, Macao SAR) 	chi 	zh-Hans-MO
Chinese (Simplified, China) 	chi 	zh-CN
Chinese (Simplified, Singapore) 	chi 	zh-SG
Chinese (Traditional, Hong Kong SAR) 	cht 	zh-HK
Chinese (Traditional, Macao SAR) 	cht 	zh-MO
Chinese (Traditional, Taiwan) 	cht 	zh-TW
Croatian 	hrv 	hr
Czech 	cze 	cs
Danish 	dan 	da
Dari 	fad 	prs-AF
Dutch 	dut 	nl
English 	eng 	en
Estonian 	est 	et
Finnish 	fin 	fi
French 	fra 	fr
French (Canada) 	frc 	fr-CA
Galician 	glg 	gl
Ganda 	lug 	lg
Georgian 	geo 	ka
German 	ger 	de
Greek 	gre 	el
Gujarati 	guj 	gu
Hausa 	hau 	ha
Hebrew 	heb 	he
Hindi 	hin 	hi
Hmong 	hmn 	hmn
Hungarian 	hun 	hu
Icelandic 	ice 	is
Indonesian 	ind 	id
Inuktitut 	iku 	iu
Irish 	gle 	ga
Italian 	ita 	it
Japanese 	jpn 	ja
Javanese 	jav 	jv
Kannada 	kan 	kn
Khmer 	khm 	km
Kinyarwanda 	kin 	rw
Korean 	kor 	ko
Kurdish 	kur 	ku
Latvian 	lav 	lv
Limbu 	lif 	lif
Lithuanian 	lit 	lt
Macedonian 	mac 	mk
Malay 	may 	ms
Malayalam 	mal 	ml
Maltese 	mlt 	mt
Marathi 	mar 	mr
Nepali 	nep 	ne
Norwegian 	nor 	no
Oriya 	ori 	or
Ossetian 	oss 	os
Pashto 	pus 	ps
Persian 	per 	fa
Polish 	pol 	pl
Portuguese 	por 	pt
Portuguese (Brazil) 	ptb 	pt-BR
Portuguese (Portugal) 	ptp 	pt-PT
Romanian 	rum 	ro
Russian 	rus 	ru
Serbian 	srp 	sr
Slovak 	slo 	sk
Slovenian 	slv 	sl
Somali 	som 	so
Spanish 	spa 	es
Sundanese 	sun 	su
Swahili 	swa 	sw
Swedish 	swe 	sv
Syriac 	syr 	syr
Tagalog 	tgl 	tl
Tajik 	tgk 	tg
Tamil 	tam 	ta
Telugu 	tel 	te
Thai 	tha 	th
Turkish 	tur 	tr
Ukrainian 	ukr 	uk
Urdu 	urd 	ur
Uzbek 	uzb 	uz
Vietnamese 	vie 	vi
Welsh 	wel 	cy
Yiddish 	yid 	yi";
        return GetLanguageCodes(table, withTradosCode: false);
    }

    public static string GetLanguageCode(this CultureCode cultureCode)
    {
        var languageMappingDatabase = DatabaseControl.InitializeDatabase();
        return languageMappingDatabase.TryGetLanguage(cultureCode, out var languageMapping)
             ? languageMapping.LanguageCode
             : string.Empty;
    }

    private static List<LanguageMapping> GetLanguageCodes(string table, bool withTradosCode)
    {
        var languageMappings = new List<LanguageMapping>();

        var lines = table.Split('\n');
        foreach (var line in lines)
        {
            var parts = line.Trim().Split('\t');
            var nameParts = parts[0].Trim().Split('(');
            var name = nameParts[0].Trim();
            var region = nameParts.Length > 1 ? nameParts[1].Trim(')', ' ') : null;
            var languageCodeParts = parts[1].Trim().Split(' ');
            var languageCode = languageCodeParts.Length > 1 ? languageCodeParts[1].Trim() : languageCodeParts[0].Trim();

            var mappedLanguage = new LanguageMapping
            {
                Name = name,
                Region = region,
                TradosCode = withTradosCode ? parts[2].Trim() : null,
                LanguageCode = languageCode
            };

            languageMappings.Add(mappedLanguage);
        }

        return languageMappings;
    }
}