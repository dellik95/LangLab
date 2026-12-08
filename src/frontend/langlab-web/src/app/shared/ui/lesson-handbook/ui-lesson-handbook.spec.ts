import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SpeechService } from '../../../core/speech/speech.service';
import { UiLessonHandbook } from './ui-lesson-handbook';

describe('lesson table audio and word menus', () => {
  it('only activates Spanish examples and reads the Spanish side of each bilingual cell', () => {
    const spoken: string[] = [];
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SpeechService, useValue: {
        supported: signal(true), isSpeaking: signal(false), isSpeakingText: () => false,
        speak: (text: string) => spoken.push(text), stop: () => {},
      } }],
    });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    fixture.componentRef.setInput('lessonId', 'lesson-r');
    fixture.componentRef.setInput('title', 'R');
    fixture.componentRef.setInput('handbook', {
      objectives: [], quiz: [], reviewLists: [],
      sections: [{ id: 'r', title: 'R', blocks: [{ notes: [], tables: [
        { headers: ['Комбінація', 'Звук', 'Приклад', 'Переклад'], rows: [['CE', '[θe]', 'cena', 'вечеря']] },
        { headers: ['Короткий R', 'Розкотистий RR'], readingColumns: [0, 1],
          rows: [['pero — але', 'perro — собака'], ['caro — дорогий', 'carro — віз'], ['coro — хор', 'corro — я біжу']] },
      ] }] }],
    });
    fixture.detectChanges();
    const host: HTMLElement = fixture.nativeElement;
    const terms = ['cena', 'pero', 'perro', 'caro', 'carro', 'coro', 'corro'];
    expect(Array.from(host.querySelectorAll('td [data-word]'), el => el.textContent)).toEqual(terms);
    expect(host.querySelectorAll('td button').length).toBe(terms.length);
    host.querySelectorAll<HTMLButtonElement>('td button').forEach(button => button.click());
    expect(spoken).toEqual(terms);
    expect(host.textContent).toContain('собака');
  });
});
