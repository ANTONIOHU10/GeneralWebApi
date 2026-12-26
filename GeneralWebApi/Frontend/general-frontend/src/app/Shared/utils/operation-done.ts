// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/operation-done.ts
import { Observable } from 'rxjs';
import { filter, map, pairwise, withLatestFrom } from 'rxjs/operators';
import { OperationState } from '../services/operation-notification.service';

/**
 * Emits each time an operation of a store facade has finished: null when it
 * succeeded, otherwise the error, which was already shown as a notification.
 */
export function operationDone(
  facade: {
    operationInProgress$: Observable<OperationState>;
    error$: Observable<string | null>;
  },
  operation: 'create' | 'update' | 'delete'
): Observable<string | null> {
  return facade.operationInProgress$.pipe(
    pairwise(),
    filter(
      ([before, now]) =>
        before.loading && before.operation === operation && !now.loading
    ),
    withLatestFrom(facade.error$),
    map(([, error]) => error)
  );
}
