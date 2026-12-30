import { ProjectColorStatus } from '../../enums/project-color-status';

export interface updatePSRColorStatusRequestV1 {
  projectStatusReportId: string;
  projectColorStatus: ProjectColorStatus;
}

export interface UpdatePSRColorStatusResponseV1 {
  projectStatusReportId: string;
}
