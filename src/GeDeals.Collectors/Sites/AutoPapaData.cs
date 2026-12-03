namespace GeDeals.Collectors;

/// <summary>
/// Make and model ids of autopapa.ge, from the search form on its list page (the script "rd-pick-config") on 2026-12-03: what had a car that day.
/// A car that is not here is still read, only the site cannot be asked for it alone.
/// </summary>
/// <remarks>Left out: makes of trucks, machines and motorcycles.</remarks>
internal static class AutoPapaData
{
    /// <param name="Models">"id=name", with "|" between them.</param>
    private sealed record Make(int Id, string Name, string Models);

    public static IEnumerable<(string Field, string Value, string SiteValue, string Make)> Options => Makes.SelectMany(make =>
    {
        var name = MyPartsConnector.MakeName(make.Name)!;
        return make.Models.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(m => m.Split('=')).Select(m => ("model", m[1], m[0], name))
            .Prepend(("make", name, $"{make.Id}", ""));
    });

    private static readonly Make[] Makes =
    [
        new(132, "AC", "3557=Cobra"),
        new(2, "Acura", "6=MDX|10=Integra"),
        new(4, "Alfa Romeo", "89=Junior|95=Giulia|4500=Stelvio|4726=tonale"),
        new(133, "ARO", "3559=10"),
        new(3, "Aston Martin", "61=DB"),
        new(1, "Audi",
            "1=A4|22=A3|23=A5|24=A6|25=A8|26=Allroad|29=Q7|36=Q5|39=S4|40=S5|41=S6|42=S8|3891=A7|3933=Q3|4407=Q8|4481=S7|4694=E-Tron|"
            + "4778=RS 7|4799=SQ8"),
        new(6, "Bentley", "113=Continental"),
        new(8, "BMW",
            "124=116|128=125|133=318|134=320|138=328|139=330|140=335|142=520|143=523|145=525|146=528|147=530|149=535|150=535 Gran Turismo|"
            + "151=540|153=550|160=650|162=728|165=735|166=740|168=750|171=840|172=850|174=M3|175=M5|176=M6|177=X5 M|178=X6 M|182=X1|183=X5|"
            + "1704=X3|1705=X4|1706=X2|2069=X6|4153=420|4154=428|4155=430|4156=435|4157=M4|4193=i3|4194=i8|4225=218|4226=220|4227=225|"
            + "4228=228|4229=235|4231=M2|4325=640|4413=440|4471=X7|4489=X6 M|4544=340|4605=M8|4606=i7|4607=XM|4625=M550i xDrive|4669=i4|"
            + "4725=230|4735=M 850"),
        new(9, "Buick", "4251=Encore|4771=Envista"),
        new(7, "BYD", "122=F8|4446=Tang|4518=SEAL|4768=Sealion 05|4781=Qin Plus"),
        new(10, "Cadillac", "205=BLS|212=Escalade|216=SRX|4416=ATS-V|4688=XT 5"),
        new(213, "Changan", "4744=Eado|4761=Qiyuan A07|4762=X5 plus|4765=Deepal S05|4786=Nevo"),
        new(11, "Chery", "228=Tiggo"),
        new(12, "Chevrolet",
            "233=Blazer|235=Camaro|237=Captiva|244=Corvette|246=Equinox|255=Malibu|267=Suburban|268=Tahoe|270=Trailblazer|2061=Cruze|"
            + "3856=Express|3924=Trax|4233=Volt|4382=Colorado|4737=Silverado"),
        new(13, "Chrysler", "277=300C|292=Pacifica|4216=200"),
        new(14, "Citroen", "4690=DS3|4691=DS4"),
        new(16, "Daihatsu", "362=Taft|4733=Cast"),
        new(17, "Dodge", "372=Challenger|373=Charger|376=Durango|377=Grand Caravan|380=Journey|384=Ram|3459=Ram 1500"),
        new(142, "Dong Feng", "3585=MPV"),
        new(18, "Ferrari", "405=California|4592=F8|4773=GTC4Lusso|4790=Roma"),
        new(19, "Fiat", "417=124|431=Fiorino|440=Punto|3447=Ducato"),
        new(242, "Fisker", "4800=Ocean"),
        new(20, "Ford",
            "458=Bronco|459=C-MAX|466=Edge|467=Escape|471=Explorer|472=F 150|473=F 250|478=Fiesta|480=Focus|483=Fusion|487=Kuga|"
            + "488=Maverick|490=Mondeo|491=Mustang|495=Ranger|506=Transit|3341=Connect|3862=Cargo|4256=Ecosport|4557=Mustang Mach-E"),
        new(21, "GAZ", "509=21"),
        new(75, "Geely", "1826=CK|4629=Monjaro|4767=Atlas|4787=Galaxy Starshine"),
        new(231, "Genesis", "4593=G70|4594=G80|4598=GV70"),
        new(22, "GMC", "561=Yukon|1709=Sierra|3900=Terrain|4240=Acadia"),
        new(24, "Honda",
            "570=Accord|574=Civic|576=CR-V|580=Fit|582=HR-V|583=Insight|591=Odyssey|594=Passport|595=Pilot|599=Shuttle|601=Stepwgn|"
            + "3464=Ridgeline|3894=Elysion|4422=VE-1|4601=FREED|4747=Jade|4750=RDX|4757=Vezel|4779=Prologue|4792=XR-V"),
        new(218, "HONGQI", "4499=E-HS9"),
        new(228, "Huawei", "4791=Maextro S800"),
        new(25, "Hummer", "610=H3"),
        new(26, "Hyundai",
            "611=Accent|616=Elantra|619=Genesis|620=Getz|624=H-1|627=I30|638=Santa Fe|640=Sonata|644=Tucson|3867=Veloster|4282=Ioniq|"
            + "4323=Kona|4385=Venue|4412=Palisade|4543=avante|4553=Santa Cruze|4610=Starex|4611=Grand Starex"),
        new(27, "Infiniti", "4257=QX70|4332=Q 50|4344=Q60|4345=QX60|4480=QX50|4656=QX80"),
        new(29, "Iveco", "681=Eurocargo"),
        new(31, "Jaguar", "692=XF|702=XK|4275=F-Pace|4418=XE"),
        new(32, "Jeep", "704=Cherokee|708=Compass|709=Grand Cherokee|711=Patriot|712=Renegade|715=Wrangler|4551=Gladiator"),
        new(233, "JETOUR", "4636=X70"),
        new(34, "Kia",
            "727=Carnival|735=K 2500|742=Optima|750=Rio|753=Sedona|756=Sorento|757=Soul|759=Sportage|4150=Forte|4271=Niro|4291=Stinger|"
            + "4386=K5|4395=Seltos|4451=EV6|4488=Telluride|4734=K4"),
        new(37, "Land Rover",
            "788=Defender|789=Discovery|791=Range Rover|792=Range Rover Sport|3846=Range Rover Evoque|3888=Range Rover Vogue|"
            + "4274=Range Rover Velar|4289=Discovery Sport|4741=LR4"),
        new(38, "Lexus",
            "802=ES 250|803=ES 300|805=ES 350|807=GS 350|811=GX 460|812=GX 470|813=IS 200|815=IS 250|816=IS 300|817=IS 350|821=LX 450|"
            + "823=LX 570|826=RX 350|827=RX 400|828=RX 450|3860=GS 450H|4212=HS 250H|4214=CT 200h|4249=NX 200|4273=RC 350|4352=UX 200|"
            + "4396=UX 200h|4404=NX 300|4410=LS 500|4477=NX 350|4478=lx 600|4483=UX250h|4603=nx250|4608=RX 500|4621=LM350h|4626=TX 350|"
            + "4630=RZ450e|4642=LX 500|4643=TX 500 H|4646=LX600|4651=NX 250|4657=nx450|4678=RC 300|4693=GS-F|4730=GX 550|4748=LX 700h|"
            + "4784=NX 350H"),
        new(222, "Li Auto", "4566=L7"),
        new(39, "Lincoln", "832=Aviator|3468=MKZ|4284=MKC|4692=Corsair"),
        new(41, "Maserati", "859=Ghibli|867=Quattroporte|4338=Levante"),
        new(42, "Maybach", "871=57|4736=S 600"),
        new(43, "Mazda",
            "876=3|878=6|887=CX-9|888=Demio|896=MX-5|909=B series|3926=CX-5|3930=Axela|4185=CX-3|4392=CX-30|4581=CX-50|4702=CX-90|"
            + "4703=CX-60"),
        new(44, "Mercedes-Benz",
            "914=220|922=450|926=A 160|927=A 170|930=A 200|935=B 180|936=B 200|938=C 180|939=C 200|940=C 220|941=C 230|942=C 240|"
            + "943=C 250|945=C 280|946=C 30 AMG|949=C 43 AMG|951=C 63 AMG|952=E 300|953=E 320|954=E 350|956=E 400|957=E 420|963=E 63 AMG|"
            + "972=G 350|973=G 400|974=G 500|975=G 55 AMG|977=GL 350|979=GL 450|980=GL 500|1023=CLS 350|1026=CLS 63 AMG|1027=E 200|"
            + "1028=E 220|1030=E 240|1031=E 250|1034=E 280|1036=GLK 350|1042=ML 320|1043=ML 350|1044=ML 400|1050=ML 63 AMG|1051=R 280|"
            + "1058=S 280|1061=S 350|1062=S 400|1067=S 450|1068=S 500|1070=S 550|1072=S 63 AMG|1073=S 65 AMG|1078=SL 380|1098=Sprinter|"
            + "1100=V 220|1104=Vario|1105=Vito|1741=200|1743=250|1746=320|1748=420|1948=E 211|1949=124|1980=ML 550|1981=C 350|1983=Viano|"
            + "3282=S 580|3284=Actros|3444=C 300|3848=CLS 550|3849=E 550|3850=G 550|3851=GL 550|3869=G 63 AMG|3895=GLA 250|3932=CLA 250|"
            + "4181=CLS 400|4195=GLA 200|4237=GLC 300|4238=GLC 350e|4239=GLC 43 AMG|4246=GLE 450|4258=C 450 AMG|4259=CLA 45 AMG|"
            + "4272=GLE 350|4279=GLE 400|4286=GLS 450|4299=V 250|4307=A 25|4324=GLE 300|4414=Metris|4437=EQC 400 4 matic|4473=GLB|"
            + "4474=GLS 400 d|4476=GLE 63|4485=GLE 43 AMG|4491=AMG GT S|4536=GLE 53 AMG|4537=E 450|4542=GLS 550|4552=E 43 AMG|4560=EQE|"
            + "4602=Maybach|4615=E53 AMG|4666=S 560|4668=EQB 350|4671=GT43|4672=CLS 450|4673=CLS 450|4681=GLE 580|4685=GLB-250|"
            + "4687=C 300 AMG|4696=GLS 63|4698=CLS 53 AMG|4699=C 400|4701=GT63|4718=GLA 45|4719=E 212|4727=GLA35|4728=V300|4729=GLS 580|"
            + "4731=A220|4740=CLE|4758=GLC 63"),
        new(46, "MG", "4353=3|4739=Roadster"),
        new(47, "Mini", "1129=Clubman|1130=Cooper|1131=Cooper S|1132=John Cooper Works|4232=Countryman"),
        new(48, "Mitsubishi",
            "1135=Airtrek|1140=Colt|1147=Eclipse|1157=L 200|1164=Mirage|1166=Outlander|1976=Pajero IO|1979=Delica|4198=Minicab|"
            + "4399=Outlander Sport"),
        new(50, "Nissan",
            "1192=100 NX|1201=Altima|1202=Armada|1216=Frontier|1220=Juke|1227=March|1232=Murano|1234=Note|1236=Pathfinder|1237=Patrol|"
            + "1238=Pixo|1245=Qashqai|1247=Quest|1250=Rogue|1251=Sentra|1252=Serena|1256=Teana|1258=Tiida|1264=Versa|1266=X-Terra|"
            + "1267=X-Trail|3886=Fuga|4136=Leaf|4322=Kicks|4745=Clipper|4746=Caravan"),
        new(53, "Opel", "1285=Astra|1287=Combo|1295=Insignia|1314=Vivaro|1772=Vectra|1773=Zafira|4250=Mokka"),
        new(54, "Peugeot", "1323=3008|1343=Expert"),
        new(220, "Polestar", "4511=2"),
        new(56, "Porsche", "1369=911|1370=Boxster|1372=Cayenne|1373=Cayman|1374=Panamera|4201=Macan|4494=Taycan|4721=Macan GTS"),
        new(57, "Renault", "1386=Kangoo|1392=Megane|1412=Trafic|1413=Twingo|3874=Premium|4166=Duster"),
        new(76, "Roewe", "1831=N1"),
        new(59, "Rover", "1781=200"),
        new(65, "Skoda", "1485=Octavia|1487=Roomster|1488=Superb|4641=KODIAQ"),
        new(120, "Smart", "3454=Fortwo|3519=City"),
        new(67, "Subaru",
            "1499=Forester|1500=Impreza|1502=Legacy|1504=Outback|3857=XV|3870=XV Crosstrek Premium|4169=BRZ|4397=Ascent|4670=WRX|"
            + "4683=Crossback|4785=Solterra"),
        new(68, "Suzuki", "1515=Carry|1521=Jimny|1531=Vitara"),
        new(238, "Tank", "4720=300"),
        new(186, "Tesla", "4140=Model S|4141=Model X|4242=Model 3|4472=Model Y|4783=Cybertruck"),
        new(69, "Toyota",
            "1535=4runner|1537=Alphard|1541=Auris|1542=Avalon|1544=Aygo|1549=Camry|1555=Corolla|1557=Land Cruiser 100|1561=Crown|"
            + "1567=FJ Cruiser|1572=Highlander|1573=Hilux|1574=Ipsum|1584=Passo|1590=Prius|1595=RAV 4|1597=Sequoia|1599=Sienna|1603=Supra|"
            + "1604=Tacoma|1607=Tundra|1610=Vista|1611=Vitz|1614=Yaris|1832=Land Cruiser Prado|2060=Venza|3445=Voxy|3861=Sienta|4128=Noah|"
            + "4179=Prius C|4191=Land Cruiser 200|4261=C-HR|4277=Prius V|4281=Aqua|4337=Prius Prime|4409=Land Cruiser 300|4417=Scion|"
            + "4490=Vellfire|4498=BZ4X|4659=Corolla Cross|4722=grand highlander|4742=Raize|4749=Frontlander|4754=Yaris Cross|4782=Pixis|"
            + "4793=BZ3x"),
        new(241, "Vinfast", "4780=VF8+"),
        new(71, "Volkswagen",
            "1641=Bora|1645=Crafter|1648=Golf|1650=Jetta|1655=New Beetle|1656=Passat|1667=Taro|1668=Tiguan|1669=Touareg|2064=Passat CC|"
            + "3922=Transporter|4223=GTI|4427=e-Tharu|4429=ID.4 Prime|4470=Atlas|4486=Arteon|4492=Taos|4493=Tayron|4521=ID.4 Pro|"
            + "4524=ID.4 Lite Pro|4599=Jetta GLI|4752=Multivan|4759=T-Cross|4770=ID Era 9X|4794=T-ROC"),
        new(72, "Volvo", "1684=940|1693=S 60|1696=S 90|1701=XC 60|1703=XC 90|4439=Polestar 2|4440=XC40|4576=C40"),
    ];
}
