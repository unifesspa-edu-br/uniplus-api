namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

internal static class ConsultaDeTeste
{
    internal static Task<Result<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>>> ConsultarAsync(
        IServiceProvider servicos, ConsultarApuracaoDaHomologacaoQuery pedido)
    {
        IVerificadorDeAcesso verificador = VerificadorQuePermiteDeTeste.Criar();
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(verificador, servicos.GetRequiredService<IDecisoesDaRequisicao>()), new AcessoAsInscricoesExibidas(verificador));
        ConsultaDaApuracaoDaHomologacao consulta = new(CriarApuracaoPaginada(servicos, projetor), projetor);
        return ConsultarApuracaoDaHomologacaoQueryHandler.Handle(pedido, consulta, CancellationToken.None);
    }

    private static ApuracaoPaginadaDaHomologacao CriarApuracaoPaginada(IServiceProvider servicos, ProjetorDaApuracao projetor) => new(
        servicos.GetRequiredService<ConfiguracaoVigenteDoProcesso>(),
        servicos.GetRequiredService<ResolvedorDaOcorrenciaDaHomologacao>(),
        projetor,
        servicos.GetRequiredService<ApuradorDaConsulta>(),
        servicos.GetRequiredService<IPaginadorEmMemoria>(),
        servicos.GetRequiredService<TimeProvider>());
}
