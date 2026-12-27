// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/certifications/certification-list/certification-list.component.ts
import { Component } from '@angular/core';
import { DocumentListComponent } from '../../employee-documents/document-list/document-list.component';
import { CERTIFICATIONS } from '../../employee-documents/document-kinds';

@Component({
  selector: 'app-certification-list',
  standalone: true,
  imports: [DocumentListComponent],
  template: `<app-document-list [kind]="kind"></app-document-list>`,
})
export class CertificationListComponent {
  readonly kind = CERTIFICATIONS;
}
