namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

internal sealed record PaginaApuradaDaHomologacao(PaginaDaApuracao Pagina, Guid VersaoRegenteId, int Ciclo, DecisoesDaProjecao Decisoes)
{
    public bool NumeroConsultavel => ProjetorDaApuracao.NumeroConsultavel(Decisoes);
}
