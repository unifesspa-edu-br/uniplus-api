namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

internal sealed record PaginaApuradaDaHomologacao(PaginaEmMemoria<LinhaApurada> Pagina, Guid VersaoRegenteId, int Ciclo, DecisaoPermitida Exercida, bool ResultadoPublicado);
