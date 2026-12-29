import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import {
  AssistantAnswer,
  AssistantQuestion,
} from 'app/contracts/assistant/assistant.model';

@Injectable({
  providedIn: 'root',
})
export class AssistantService extends BaseHttpService {
  ask(question: AssistantQuestion): Observable<AssistantAnswer> {
    return this.post<AssistantAnswer>('/assistant/questions', question);
  }
}
