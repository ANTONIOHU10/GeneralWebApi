import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { Budget, SaveBudget } from 'app/contracts/budgets/budget.model';

@Injectable({
  providedIn: 'root',
})
export class BudgetService extends BaseHttpService {
  private readonly endpoint = '/budgets';

  getBudget(year: number): Observable<Budget> {
    return this.get<Budget>(`${this.endpoint}/${year}`);
  }

  save(year: number, budget: SaveBudget): Observable<{ version: number }> {
    return this.put<{ version: number }>(`${this.endpoint}/${year}`, budget);
  }
}
