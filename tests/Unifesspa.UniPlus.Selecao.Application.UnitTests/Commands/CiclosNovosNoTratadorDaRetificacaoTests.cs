namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// Os ciclos novos no tratador da retificação: a forma é conferida junto da forma do documento, antes do bloqueio e acumulada
/// depois da do documento, e a conferência deles vem depois da do ciclo recursal, sem nada salvo quando algo é recusado.
/// </summary>
public sealed class CiclosNovosNoTratadorDaRetificacaoTests
{
    private static readonly CicloNovoNoPedido ItemSemLugar = new(null, null, "RESULTADO_PROVA", "PRELIMINAR");

    private static RetificarProcessoSeletivoCommand Comando(Guid processoId, string? configuracao, params CicloNovoNoPedido?[] ciclosNovos) => new(
        processoId,
        PrecondicaoIfMatch.Curinga,
        configuracao,
        "Prorrogação da prova",
        new EditalDeclarado("001/2026-R1", null, null, Guid.CreateVersion7(), null),
        NovoAto(),
        ciclosNovos);

    [Fact(DisplayName = "A forma dos ciclos novos é recusada antes do bloqueio do processo, e nada é lido nem salvo")]
    public async Task FormaDosCiclos_RecusaAntesDoBloqueio()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();

        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(Comando(cenario.Processo.Id, ConfiguracaoDeTeste.SemMudancas, ItemSemLugar));

        FieldError recusa = resposta.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("ciclosNovos[0]");
        recusa.Error.Code.Should().Be(CodigosDeValidacao.Regra);
        eventos.Should().BeEmpty();
        await cenario.Servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterParaRetificacaoAsync(default, default);
        await cenario.Servicos.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact(DisplayName = "A recusa do documento e a dos ciclos novos saem juntas, a do documento primeiro, antes do bloqueio")]
    public async Task DocumentoEciclos_AcumulamNaOrdem()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();

        (Result resposta, _) = await cenario.Servicos.RetificarAsync(Comando(cenario.Processo.Id, configuracao: null, null, ItemSemLugar));

        resposta.Errors.Select(static recusa => recusa.Field).Should().Equal("configuracao", "ciclosNovos[0]", "ciclosNovos[1]");
        await cenario.Servicos.Repositorio.DidNotReceiveWithAnyArgs().ObterParaRetificacaoAsync(default, default);
    }

    [Fact(DisplayName = "O ciclo novo declarado sem preliminar aberto é recusado depois do ciclo recursal aberto, e nada é salvo")]
    public async Task CicloNovoRecusado_VemDepoisDoCicloRecursal_SemSalvar()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        cenario.ComPreliminarPublicadoEDefinitivoPendente();
        CicloNovoNoPedido definitivo = new("fase", null, "RESULTADO_PROVA", "DEFINITIVO");

        (Result resposta, IEnumerable<object> eventos) = await cenario.Servicos.RetificarAsync(Comando(cenario.Processo.Id, ConfiguracaoDeTeste.SemMudancas, definitivo));

        resposta.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("/cronograma/fases", ProcessoSeletivoErrorCodes.RetificacaoDesfazCicloRecursalAberto),
            ("ciclosNovos[0]", RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto));
        eventos.Should().BeEmpty();
        await cenario.Servicos.Atos.Received(1).ListarDoProcessoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>());
        await cenario.Servicos.UnitOfWork.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
        cenario.Servicos.UnitOfWork.Received().DescartarAlteracoesNaoSalvas();
    }
}
