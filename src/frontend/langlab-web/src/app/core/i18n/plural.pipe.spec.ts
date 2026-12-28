import { pluralizeNoun } from './plural.pipe';

describe('pluralizeNoun', () => {
  it('applies exact Ukrainian plural rules across one, few, and many', () => {
    expect(pluralizeNoun(1, 'course', 'uk')).toBe('курс');
    expect(pluralizeNoun(2, 'course', 'uk')).toBe('курси');
    expect(pluralizeNoun(4, 'course', 'uk')).toBe('курси');
    expect(pluralizeNoun(5, 'course', 'uk')).toBe('курсів');
    expect(pluralizeNoun(11, 'course', 'uk')).toBe('курсів');
    expect(pluralizeNoun(21, 'course', 'uk')).toBe('курс');

    expect(pluralizeNoun(1, 'exercise', 'uk')).toBe('вправа');
    expect(pluralizeNoun(3, 'exercise', 'uk')).toBe('вправи');
    expect(pluralizeNoun(12, 'exercise', 'uk')).toBe('вправ');

    expect(pluralizeNoun(1, 'word', 'uk')).toBe('слово');
    expect(pluralizeNoun(2, 'word', 'uk')).toBe('слова');
    expect(pluralizeNoun(0, 'word', 'uk')).toBe('слів');
  });

  it('applies English singular and plural forms', () => {
    expect(pluralizeNoun(1, 'course', 'en')).toBe('course');
    expect(pluralizeNoun(0, 'course', 'en')).toBe('courses');
    expect(pluralizeNoun(11, 'course', 'en')).toBe('courses');
  });
});
