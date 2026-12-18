namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ConsultaDaApuracao;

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

public sealed class RecusasDaConsultaTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
    private readonly IApuracaoDaHomologacao _apuracao = Substitute.For<IApuracaoDaHomologacao>();
    private readonly DecisoesDeAcessoDeTeste _persona = new("teste", PermissaoSelecao.DadosPublicosConsultar);

    [Fact]
    public async Task Consultar_VersaoAlteradaEFiltroSemPermissao_SomaRecusasAntesDeLerInscricoes()
    {
        Result<ConsultarApuracaoDaHomologacaoResult> resultado = await ConsultarAsync(Guid.NewGuid(), "A");
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou), ("numeroDaInscricao", ApuracaoDaHomologacaoErrorCodes.NumeroNaoConsultavel));
        await _inscricoes.DidNotReceiveWithAnyArgs().ListarEnviadasDoProcessoAsync(default, default, default, default, default, default!, default);
        await _apuracao.DidNotReceiveWithAnyArgs().ApurarComRecusasPorInscricaoAsync(default!, default, default, default, default);
    }

    private Task<Result<ConsultarApuracaoDaHomologacaoResult>> ConsultarAsync(Guid versao, string numero)
    {
        Guid banca = Guid.NewGuid(), fase = Guid.NewGuid();
        AtoAutorizadoDaBanca ato = new(versao, new UnidadeDaFase(fase, DecisoesDeAcessoDeTeste.UnidadeDona), fase,
            VinculosDaBanca.From(fase, banca).Value!);
        ConsultarApuracaoDaHomologacaoQuery query = new(_cenario.ProcessoId, fase, banca, ato, SugestaoPedida.Todas,
            numero, new(null, null, 20, PaginationDirection.Next));
        _cenario.Processos.ObterUnidadeENomeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeENomeDoProcesso(DecisoesDeAcessoDeTeste.UnidadeDona, "Processo"));
        return ConsultarApuracaoDaHomologacaoQueryHandler.Handle(query, Servico(), CancellationToken.None);
    }

    private ConsultaDaApuracaoDaHomologacao Servico()
    {
        ConfiguracaoVigenteDoProcesso configuracoes = new(_cenario.Processos, _cenario.Codecs);
        ProjetorDaApuracao projetor = new(new ProjetorDeItens(_persona.Verificador, Substitute.For<IDecisoesDaRequisicao>()),
            new PortaDePermissaoPorPar<PermissaoSelecao>(), _persona.Verificador);
        return new(new(configuracoes, new(configuracoes, null!), projetor, new(new(new(_inscricoes)), _apuracao),
            Substitute.For<IPaginadorDaApuracao>(), _cenario.Processos, TimeProvider.System), projetor);
    }
}
