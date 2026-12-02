export interface GrammarTableRow {
  readonly col1: string;
  readonly col2: string;
  readonly exampleEs: string;
  readonly translationUk: string;
  readonly translationEn: string;
}

export interface GrammarTopic {
  readonly id: string;
  readonly level: 'A1' | 'A2' | 'B1' | 'B2';
  readonly titleUk: string;
  readonly titleEn: string;
  readonly subtitleUk: string;
  readonly subtitleEn: string;
  readonly formulaEs: string;
  readonly col1HeaderUk: string;
  readonly col1HeaderEn: string;
  readonly col2HeaderUk: string;
  readonly col2HeaderEn: string;
  readonly rows: readonly GrammarTableRow[];
  readonly tipUk: string;
  readonly tipEn: string;
}

export const SPANISH_GRAMMAR_TOPICS: readonly GrammarTopic[] = [
  {
    id: 'reflexive-verbs',
    level: 'A2',
    titleUk: 'Зворотні дієслова (Verbos reflexivos)',
    titleEn: 'Reflexive Verbs (Verbos reflexivos)',
    subtitleUk: 'Вживаються, коли дія спрямована на самого виконавця (щоденна рутина, самопочуття).',
    subtitleEn: 'Used when the subject performs an action on itself (daily routines, feelings).',
    formulaEs: 'Sujeto + pronombre reflexivo (me / te / se / nos / os / se) + verbo',
    col1HeaderUk: 'Особа',
    col1HeaderEn: 'Subject',
    col2HeaderUk: 'Займенник',
    col2HeaderEn: 'Pronoun',
    rows: [
      { col1: 'Yo', col2: 'me', exampleEs: 'Me levanto a las siete.', translationUk: 'Я прокидаюся о сьомій.', translationEn: 'I get up at seven.' },
      { col1: 'Tú', col2: 'te', exampleEs: 'Te duchas después del deporte.', translationUk: 'Ти приймаєш душ після спорту.', translationEn: 'You shower after sports.' },
      { col1: 'Él / Ella / Usted', col2: 'se', exampleEs: 'Se viste muy bien.', translationUk: 'Він/вона дуже гарно одягається.', translationEn: 'He/she dresses very well.' },
      { col1: 'Nosotros/as', col2: 'nos', exampleEs: 'Nos preparamos para el viaje.', translationUk: 'Ми готуємося до подорожі.', translationEn: 'We get ready for the trip.' },
      { col1: 'Vosotros/as', col2: 'os', exampleEs: 'Os acostáis temprano.', translationUk: 'Ви лягаєте спати рано.', translationEn: 'You (pl.) go to bed early.' },
      { col1: 'Ellos / Ellas / Ustedes', col2: 'se', exampleEs: 'Se relajan en la playa.', translationUk: 'Вони відпочивають на пляжі.', translationEn: 'They relax on the beach.' },
    ],
    tipUk: 'З інфінітивом займенник можна ставити або перед дієсловом («Me quiero duchar»), або приєднувати в кінець («Quiero ducharme»).',
    tipEn: 'With an infinitive, place the reflexive pronoun either before the conjugated verb ("Me quiero duchar") or attached to the infinitive ("Quiero ducharme").',
  },
  {
    id: 'ser-vs-estar',
    level: 'A1',
    titleUk: 'Ser і Estar',
    titleEn: 'Ser vs. Estar',
    subtitleUk: 'Обидва дієслова означають «бути», але ser описує суть і постійні риси, а estar — розташування і стани.',
    subtitleEn: 'Both mean "to be", but ser describes identity & permanent traits while estar describes location & states.',
    formulaEs: 'SER (DOCTOR: identidad, origen, profesión, hora)  ≠  ESTAR (PLACE: ubicación, estado, emoción)',
    col1HeaderUk: 'Дієслово',
    col1HeaderEn: 'Verb',
    col2HeaderUk: 'Ситуація',
    col2HeaderEn: 'Context',
    rows: [
      { col1: 'ser', col2: 'Походження / професія', exampleEs: 'Soy de Ucrania y soy programador.', translationUk: 'Я з України і працюю програмістом.', translationEn: 'I am from Ukraine and I am a developer.' },
      { col1: 'ser', col2: 'Час і дати', exampleEs: 'Son las ocho de la tarde.', translationUk: 'Зараз восьма година вечора.', translationEn: 'It is eight in the evening.' },
      { col1: 'estar', col2: 'Місце розташування', exampleEs: 'Madrid está en el centro de España.', translationUk: 'Мадрид розташований у центрі Іспанії.', translationEn: 'Madrid is in the center of Spain.' },
      { col1: 'estar', col2: 'Емоції та стани', exampleEs: 'Hoy estoy muy contento.', translationUk: 'Сьогодні я дуже задоволений.', translationEn: 'Today I am very happy.' },
    ],
    tipUk: 'Увага: для місцезнаходження людей, міст і предметів завжди вживається «estar» («Estoy en Madrid», ніколи «Soy en Madrid»!).',
    tipEn: 'Watch out: physical location of people, cities, and objects always takes "estar" ("Estoy en Madrid", never "Soy en Madrid").',
  },
  {
    id: 'por-vs-para',
    level: 'A2',
    titleUk: 'Por і Para',
    titleEn: 'Por vs. Para',
    subtitleUk: 'Прийменник por передає причину, обмін і шлях, тоді як para вказує на мету, адресата та дедлайн.',
    subtitleEn: 'Use por for cause, exchange, and route; use para for destination, recipient, goal, and deadlines.',
    formulaEs: 'POR (causa, duración, precio, medio)  ≠  PARA (objetivo, destinatario, fecha límite)',
    col1HeaderUk: 'Прийменник',
    col1HeaderEn: 'Preposition',
    col2HeaderUk: 'Значення',
    col2HeaderEn: 'Usage',
    rows: [
      { col1: 'por', col2: 'Причина / подяка', exampleEs: 'Gracias por tu ayuda.', translationUk: 'Дякую за твою допомогу.', translationEn: 'Thank you for your help.' },
      { col1: 'por', col2: 'Ціна / обмін', exampleEs: 'Pagué diez euros por el libro.', translationUk: 'Я заплатив десять євро за книгу.', translationEn: 'I paid ten euros for the book.' },
      { col1: 'para', col2: 'Мета (+ інфінітив)', exampleEs: 'Estudio español para viajar.', translationUk: 'Я вчу іспанську, щоб подорожувати.', translationEn: 'I study Spanish in order to travel.' },
      { col1: 'para', col2: 'Дедлайн / адресат', exampleEs: 'Este regalo es para ti.', translationUk: 'Цей подарунок для тебе.', translationEn: 'This gift is for you.' },
    ],
    tipUk: 'Для частин доби без точної години використовуй «por»: por la mañana, por la tarde, por la noche.',
    tipEn: 'For general parts of the day without a specific clock hour, always use "por": por la mañana, por la tarde, por la noche.',
  },
  {
    id: 'past-tenses',
    level: 'A2',
    titleUk: 'Минулі часи (Indefinido vs. Imperfecto)',
    titleEn: 'Past Tenses (Preterite vs. Imperfect)',
    subtitleUk: 'Pretérito Indefinido описує завершені події («вчора пішов»), а Imperfecto — фон і звички («раніше ходив»).',
    subtitleEn: 'Use Preterite for completed past actions ("yesterday I went") and Imperfect for habits & background descriptions.',
    formulaEs: 'Ayer / El año pasado → Indefinido (fui, comí)  |  Antes / Siempre → Imperfecto (iba, comía)',
    col1HeaderUk: 'Час',
    col1HeaderEn: 'Tense',
    col2HeaderUk: 'Маркери',
    col2HeaderEn: 'Markers',
    rows: [
      { col1: 'Indefinido', col2: 'ayer, anoche, el lunes', exampleEs: 'Ayer fui al restaurante con mis amigos.', translationUk: 'Учора я ходив до ресторану з друзями.', translationEn: 'Yesterday I went to the restaurant with friends.' },
      { col1: 'Indefinido', col2: 'завершена дія', exampleEs: 'Pedimos una paella deliciosa.', translationUk: 'Ми замовили смачну паелью.', translationEn: 'We ordered a delicious paella.' },
      { col1: 'Imperfecto', col2: 'antes, de niño, siempre', exampleEs: 'Antes vivía cerca del mar.', translationUk: 'Раніше я жив біля моря.', translationEn: 'I used to live near the sea.' },
      { col1: 'Комбінація', col2: 'фон + подія', exampleEs: 'Cuando caminaba por el parque, empezó a llover.', translationUk: 'Коли я гуляв парком, почався дощ.', translationEn: 'While I was walking in the park, it started to rain.' },
    ],
    tipUk: 'З маркером «ayer» (учора) вживай завершений минулий час: «Ayer fui», а не теперішній «Ayer voy».',
    tipEn: 'With the marker "ayer" (yesterday), use the preterite ("Ayer fui"), never the present tense ("Ayer voy").',
  },
  {
    id: 'subjunctive-intro',
    level: 'B1',
    titleUk: 'Вступ до Subjuntivo (Modo subjuntivo)',
    titleEn: 'Intro to Subjunctive (Modo subjuntivo)',
    subtitleUk: 'Виражає побажання, сумніви, емоції та рекомендації після «que» при зміні підмета.',
    subtitleEn: 'Expresses wishes, doubts, emotions, and recommendations after "que" when the subject changes.',
    formulaEs: 'Deseo / Emoción / Duda + que + Presente de Subjuntivo (-ar → -e, -er/-ir → -a)',
    col1HeaderUk: 'Тригер',
    col1HeaderEn: 'Trigger',
    col2HeaderUk: 'Форма',
    col2HeaderEn: 'Form',
    rows: [
      { col1: 'Espero que...', col2: 'hablar → hables', exampleEs: 'Espero que hables con calma.', translationUk: 'Сподіваюся, ти поговориш спокійно.', translationEn: 'I hope you speak calmly.' },
      { col1: 'Quiero que...', col2: 'venir → vengas', exampleEs: 'Quiero que vengas a la fiesta.', translationUk: 'Я хочу, щоб ти прийшов на вечірку.', translationEn: 'I want you to come to the party.' },
      { col1: 'Ojalá...', col2: 'tener → tengas', exampleEs: '¡Ojalá tengas un buen viaje!', translationUk: 'Хай у тебе буде гарна подорож!', translationEn: 'Hopefully you have a great trip!' },
    ],
    tipUk: 'Якщо підмет в обох частинах однаковий, Subjuntivo не потрібен — вживай інфінітив («Quiero viajar», але «Quiero que tú viajes»).',
    tipEn: 'When both clauses share the same subject, skip the subjunctive and use an infinitive ("Quiero viajar", vs. "Quiero que tú viajes").',
  },
];
