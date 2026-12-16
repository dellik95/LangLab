import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UiLessonHandbook } from './ui-lesson-handbook';
import type { LessonProgressChangeEvent } from './handbook.models';

describe('whole exercise check', () => {
  for (const kind of ['gaps', 'translations']) {
    it('checks both ' + kind + ' with one action and keeps preview local', async () => {
      TestBed.configureTestingModule({ providers: [provideRouter([])] });
      const fixture = TestBed.createComponent(UiLessonHandbook);
      const events: LessonProgressChangeEvent[] = [];
      const host: HTMLElement = fixture.nativeElement;
      fixture.componentInstance.progressChange.subscribe(event => events.push(event));
      fixture.componentRef.setInput('lessonId', 'a');
      fixture.componentRef.setInput('title', 'Hola');
      fixture.componentRef.setInput('handbook', {
        objectives: [], quiz: [], reviewLists: [], sections: [],
        practice: { words: [], gaps: [], translations: [], [kind]: [
          { prompt: 'first', solution: 'uno' }, { prompt: 'second', solution: 'dos' },
        ] },
      });
      for (const mode of ['preview', 'demo', 'student']) {
        fixture.componentRef.setInput('mode', mode);
        fixture.detectChanges();
        const fields = host.querySelectorAll<HTMLInputElement>('ll-handbook-prompts input');
        expect(fields).toHaveLength(2);
        fields.forEach((field, i) => {
          field.value = i ? 'wrong' : 'Uno';
          field.dispatchEvent(new Event('input'));
          fixture.detectChanges();
        });
        const buttons = host.querySelectorAll<HTMLButtonElement>('ll-handbook-prompts ll-button button');
        expect(buttons).toHaveLength(1);
        const before = events.length;
        buttons[0].click();
        fixture.detectChanges();
        expect(fields[1].getAttribute('aria-invalid')).toBe('true');
        expect(events.length - before).toBe(mode === 'student' ? 1 : 0);
        fields[1].value = 'dos';
        fields[1].dispatchEvent(new Event('input'));
        fixture.detectChanges();
        buttons[0].click();
        fixture.detectChanges();
        expect(fields[1].getAttribute('aria-invalid')).toBe('false');
      }
      expect(events.at(-1)?.progressPercent).toBe(100);
    });
  }
});
