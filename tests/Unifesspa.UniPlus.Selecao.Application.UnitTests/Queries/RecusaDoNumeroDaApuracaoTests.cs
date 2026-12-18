namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;
using NSubstitute;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecusaDoNumeroDaApuracaoTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly DecisoesDeAcessoDeTeste _persona = new("teste", PermissaoSelecao.DadosPublicosConsultar);

    [Fact]
    public async Task Consultar_NumeroSemPermissao_ExplicaComoCorrigir()
    {
        Guid fase = Guid.NewGuid();
        AtoAutorizadoDaBanca ato = new(Guid.NewGuid(), new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, Guid.NewGuid()).Value!);
        ConsultarApuracaoDaHomologacaoQuery query = new(_cenario.ProcessoId, fase, Guid.NewGuid(), ato,
            SugestaoPedida.Todas, "A", new(null, null, 20, PaginationDirection.Next));
        _cenario.Processos.ObterUnidadeENomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "Processo"));
        Result<ConsultarApuracaoDaHomologacaoResult> resultado = await ConsultarApuracaoDaHomologacaoQueryHandler.Handle(query, Servico(), CancellationToken.None);
        resultado.Errors.Single(erro => erro.Error.Code == ApuracaoDaHomologacaoErrorCodes.NumeroNaoConsultavel).Error.Message
            .Should().Be("Você não tem permissão para consultar o número de inscrição. Retire esse filtro.");
    }

    private ConsultaDaApuracaoDaHomologacao Servico()
    {
        ConfiguracaoVigenteDoProcesso configuracoes = new(_cenario.Processos, _cenario.Codecs);
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(_persona.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new PortaDePermissaoPorPar<PermissaoSelecao>(), _persona.Verificador);
        return new(new(configuracoes, new(configuracoes, null!), projetor,
            new(new(new(Substitute.For<IInscricaoRepository>())), Substitute.For<IApuracaoDaHomologacao>()),
            Substitute.For<IPaginadorDaApuracao>(), _cenario.Processos, new Microsoft.Extensions.Time.Testing.FakeTimeProvider()), projetor);
    }
}
