import { Service } from '@angular/core';
import { Subject } from 'rxjs';

// Account changes must synchronously reset mounted stores without importing student features.
@Service()
export class SessionInvalidation {
  readonly progress = new Subject<void>();
}
