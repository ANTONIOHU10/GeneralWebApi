// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/identity-documents/identity-document-list/identity-document-list.component.ts
import { Component } from '@angular/core';
import { DocumentListComponent } from '../../employee-documents/document-list/document-list.component';
import { IDENTITY_DOCUMENTS } from '../../employee-documents/document-kinds';

@Component({
  selector: 'app-identity-document-list',
  standalone: true,
  imports: [DocumentListComponent],
  template: `<app-document-list [kind]="kind"></app-document-list>`,
})
export class IdentityDocumentListComponent {
  readonly kind = IDENTITY_DOCUMENTS;
}
