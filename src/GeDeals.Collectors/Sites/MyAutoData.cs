namespace GeDeals.Collectors;

/// <summary>Id tables of myauto.ge, taken from its public start page on 2026-12-02. Unknown ids are not an error.</summary>
internal static class MyAutoData
{
    public static readonly IReadOnlyDictionary<int, string> Makes = new Dictionary<int, string>
    {
        [1] = "Alfa Romeo", [2] = "Audi", [3] = "BMW", [4] = "Cadillac", [5] = "Chevrolet", [6] = "Chrysler", [7] = "Citroen", [8] = "Daewoo",
        [9] = "Daihatsu", [10] = "Dodge", [11] = "Fiat", [12] = "Ford", [13] = "GMC", [14] = "Honda", [15] = "Hummer", [16] = "Hyundai",
        [17] = "Isuzu", [18] = "Jaguar", [19] = "Jeep", [20] = "Kia", [21] = "Lancia", [22] = "Land Rover", [23] = "Lexus", [24] = "Mazda",
        [25] = "Mercedes-Benz", [26] = "Mercury", [28] = "Mini", [29] = "Mitsubishi", [30] = "Nissan", [31] = "Opel", [32] = "Peugeot",
        [33] = "Porsche", [34] = "Renault", [35] = "Rover", [36] = "Saab", [37] = "Seat", [38] = "Skoda", [39] = "Subaru", [40] = "Suzuki",
        [41] = "Toyota", [42] = "Volkswagen", [43] = "Volvo", [44] = "VAZ", [45] = "GAZ", [48] = "Moskvich", [53] = "Infiniti", [54] = "Pontiac",
        [55] = "Scion", [56] = "Oldsmobile", [58] = "Lincoln", [62] = "Iveco", [64] = "Ssangyong", [69] = "Buick", [70] = "Acura",
        [73] = "Lamborghini", [74] = "Ferrari", [75] = "Maserati", [76] = "Aston Martin", [77] = "Saleen", [78] = "Bentley", [79] = "Rolls-Royce",
        [80] = "Maybach", [84] = "Chery", [85] = "JAC", [87] = "BYD", [88] = "Roewe", [89] = "Geely", [90] = "Changfeng", [92] = "Tata",
        [93] = "Saturn", [95] = "UAZ", [97] = "ZAZ", [130] = "Hafei", [138] = "Great wall", [143] = "Foton", [146] = "Dongfeng", [155] = "Tesla",
        [158] = "Xingtai", [159] = "Karsan", [161] = "Changan", [162] = "Lifan", [166] = "MG", [167] = "Hyster", [176] = "Haval", [179] = "Niewiadow",
        [183] = "Fisker", [207] = "Brilliance", [237] = "CPI", [244] = "DM Telai", [341] = "Lotus", [360] = "FAW", [374] = "Bugatti",
        [376] = "Zxauto", [377] = "LTI", [390] = "YTO", [397] = "Soueast", [400] = "Baic", [401] = "Lonking", [403] = "Mclaren", [410] = "Proton",
        [422] = "Iran Khodro", [424] = "Smart", [441] = "AMC", [457] = "Dacia", [473] = "Arcfox", [477] = "Zeekr", [481] = "Voyah", [485] = "Hongqi",
        [489] = "Huawei", [493] = "Lixiang", [497] = "Xpeng", [537] = "Datsun", [545] = "Saic Motor", [549] = "Zukida", [553] = "Mitsuoka",
        [577] = "Genesis", [591] = "Yuanxin Energy's", [599] = "Euler", [603] = "NIO", [615] = "Linde", [619] = "Shade Xtreme", [635] = "Jetour",
        [639] = "Hiphi", [642] = "Aion", [778] = "DS Automobiles", [786] = "Renault Samsung", [814] = "Neta", [991] = "Exeed", [1016] = "Skywell",
        [1177] = "Huawei Inside", [1181] = "Avatr", [1209] = "Polestar", [1237] = "Dayun", [1241] = "Xiaomi", [1249] = "Izh", [1261] = "Lynk & Co",
        [1287] = "Gonow", [1323] = "Sena", [1347] = "Forthing", [1351] = "IM Motors", [1355] = "AIQAR", [1379] = "Vauxhall", [1399] = "Rivian",
        [1411] = "MPM", [1439] = "OMODA", [1443] = "Mahindra", [1455] = "Leapmotor", [1467] = "Aito", [1471] = "Wuling", [1479] = "Maxus",
        [1491] = "GWM", [1495] = "Wey", [1499] = "Baojun", [1521] = "Baw", [1548] = "Sunbeam", [1552] = "Bertone", [1556] = "Lucid", [1588] = "GAC",
        [1639] = "Vanderhall", [1646] = "Hycan", [1664] = "Cupra", [1669] = "Bestune", [1670] = "Kandi", [1702] = "VinFast", [1742] = "Denza",
        [1760] = "HIGER", [1772] = "KAIYI", [1787] = "INEOS",
    };

    public static readonly IReadOnlyDictionary<int, string> Locations = new Dictionary<int, string>
    {
        [1] = "საქართველო", [2] = "თბილისი", [3] = "ქუთაისი", [4] = "ბათუმი", [5] = "სოხუმი", [6] = "ცხინვალი", [7] = "ფოთი", [8] = "თელავი",
        [9] = "ზუგდიდი", [10] = "ოზურგეთი", [11] = "ამბროლაური", [12] = "ხაშური", [13] = "გორი", [14] = "ახალქალაქი", [15] = "რუსთავი",
        [16] = "მცხეთა", [19] = "გერმანია", [20] = "ჰოლანდია", [21] = "აშშ", [22] = "იაპონია", [23] = "გზაში საქ.-სკენ", [24] = "სხვა",
        [28] = "რუსეთი", [29] = "საზღვარგარეთი", [30] = "რუსთავის ავტობაზრობა", [31] = "ახალციხე", [32] = "ინგლისი", [33] = "ევროპა", [35] = "დუბაი",
        [36] = "ზესტაფონი", [37] = "ახმეტა", [38] = "ბორჯომი", [39] = "კასპი", [40] = "საგარეჯო", [41] = "ქობულეთი", [42] = "იტალია",
        [43] = "ირლანდია", [44] = "გურჯაანი", [45] = "საფრანგეთი", [46] = "ესპანეთი", [47] = "მარტვილი", [48] = "ჭიათურა", [52] = "ჩხოროწყუ",
        [53] = "დუშეთი", [54] = "ლაგოდეხი", [55] = "სენაკი", [56] = "სიღნაღი", [57] = "ქარელი", [58] = "გარდაბანი", [59] = "მარნეული",
        [60] = "სამხ. კორეა", [61] = "სამტრედია", [62] = "მესტია", [63] = "საჩხერე", [64] = "ხობი", [65] = "უკრაინა", [66] = "თიანეთი",
        [69] = "ჩინეთი", [70] = "კანადა", [71] = "ფოთის გეზ-ი", [72] = "ბათუმის გეზ-ი", [74] = "ყვარელი", [75] = "ტყიბული", [76] = "დედოფლისწყარო",
        [77] = "ონი", [78] = "ბოლნისი", [79] = "თურქეთი", [80] = "წყალტუბო", [81] = "თეთრიწყარო", [82] = "თიანეთი", [83] = "ხარაგაული",
        [84] = "წალკა", [85] = "წალენჯიხა", [86] = "წეროვანი", [87] = "ლანჩხუთი", [88] = "სართიჭალა", [91] = "ხონი", [93] = "პოლონეთი",
        [96] = "ნინოწმინდა", [97] = "ასპინძა", [101] = "აბაშა", [109] = "ცაგერი", [113] = "კავკასიის ავტომარკეტი", [116] = "ჩაქვი",
        [119] = "ჩოხატაური", [122] = "თერჯოლა", [125] = "სომხეთი", [127] = "ლეჩხუმი", [131] = "დმანისი", [133] = "ურეკი", [137] = "გუდაური",
        [139] = "ვანი", [143] = "ბაღდათი",
    };
}
