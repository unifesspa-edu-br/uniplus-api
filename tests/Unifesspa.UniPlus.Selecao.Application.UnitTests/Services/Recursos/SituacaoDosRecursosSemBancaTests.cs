namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.RecursoContraAClassificacaoDoPsr;

public sealed class SituacaoDosRecursosSemBancaTests
{
    private readonly CenarioDoRecursoDeUmaChamada _apoio = new();
    private readonly EditalComTodosOsRecursosDeTeste _edital = new();

    [Fact(DisplayName = "No modo manual, a unidade pode indicar a banca do recurso da chamada")]
    public async Task LerAsync_ChamadaManual_PermiteIndicar()
    {
        JulgamentoDeRecurso julgamento = PrepararChamada();
        _apoio.Cenario.Modo(new FormaEmVigor(FormaDeEncaminhamento.Manual, 1));
        RecursoComSituacao resultado = (await LerAsync(julgamento)).Should().ContainSingle().Subject;
        resultado.Opcoes.PodeIndicar.Should().BeTrue();
        resultado.Opcoes.PodeEncaminhar.Should().BeFalse();
        resultado.BancasDaChamada.Should().NotBeNull();
        resultado.BancasForaDeChamada.Should().BeEmpty();
    }

    [Fact(DisplayName = "No modo automático, a unidade pode encaminhar o recurso da chamada")]
    public async Task LerAsync_ChamadaAutomatica_PermiteEncaminhar()
    {
        JulgamentoDeRecurso julgamento = PrepararChamada();
        RecursoComSituacao resultado = (await LerAsync(julgamento)).Should().ContainSingle().Subject;
        resultado.Opcoes.PodeEncaminhar.Should().BeTrue();
        resultado.Opcoes.PodeIndicar.Should().BeFalse();
        resultado.Opcoes.BancasQuePodemReceber.Should().Contain(_edital.Recursos[0].Id);
    }

    [Fact(DisplayName = "Fora de chamada, uma banca permite o encaminhamento")]
    public async Task LerAsync_ForaDeChamadaComUmaBanca_PermiteEncaminhar()
    {
        JulgamentoDeRecurso julgamento = _apoio.Cenario.Aberto();
        Guid banca = Guid.CreateVersion7();
        _apoio.Cenario.Vigora(julgamento, ComBancasDeRecurso(CenarioDoRecursoDeUmaChamada.Psr, banca));
        RecursoComSituacao resultado = (await LerAsync(julgamento)).Should().ContainSingle().Subject;
        resultado.Opcoes.PodeEncaminhar.Should().BeTrue();
        resultado.BancasDaChamada.Should().BeNull();
        resultado.BancasForaDeChamada.Select(static item => item.Id).Should().Equal(banca);
        resultado.BancaDoParecerId.Should().BeNull();
    }

    [Fact(DisplayName = "O recurso que deixou de aguardar banca não aparece")]
    public async Task LerAsync_RecursoNaoRetornado_ExcluiDaPagina()
    {
        JulgamentoDeRecurso julgamento = _apoio.Cenario.Aberto();
        Devolver();
        IReadOnlyList<RecursoComSituacao> resultado = await Criar().LerAsync(
            julgamento.ProcessoSeletivoId, [DaPagina(julgamento)], CancellationToken.None);
        resultado.Should().BeEmpty();
        await _apoio.Cenario.Cadastros.DidNotReceiveWithAnyArgs().ListarEncerradasAsync(default, default!, default);
    }

    [Fact(DisplayName = "Uma página só de chamada não lê a configuração vigente")]
    public async Task LerAsync_SomenteChamada_NaoLeVigente()
    {
        JulgamentoDeRecurso julgamento = PrepararChamada();
        await LerAsync(julgamento);
        await _apoio.Cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
    }

    [Fact(DisplayName = "Os recursos aparecem na ordem da página")]
    public async Task LerAsync_JulgamentosEmOutraOrdem_PreservaOrdemDaPagina()
    {
        JulgamentoDeRecurso primeiro = PrepararChamada();
        JulgamentoDeRecurso segundo = _apoio.ComRecurso(_edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
        Devolver(segundo, primeiro);
        IReadOnlyList<RecursoComSituacao> resultado = await Criar().LerAsync(
            _apoio.Processo, [DaPagina(primeiro), DaPagina(segundo)], CancellationToken.None);
        resultado.Select(static item => item.Recurso.JulgamentoId).Should().Equal(primeiro.Id, segundo.Id);
    }

    [Fact(DisplayName = "A leitura das bancas encerradas reúne os recursos da página")]
    public async Task LerAsync_VariosRecursos_LeEncerradasUmaVezAlemDaAptidao()
    {
        JulgamentoDeRecurso primeiro = PrepararChamada();
        JulgamentoDeRecurso segundo = _apoio.ComRecurso(_edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
        Devolver(primeiro, segundo);
        await Criar().LerAsync(_apoio.Processo, [DaPagina(primeiro), DaPagina(segundo)], CancellationToken.None);
        await _apoio.Cenario.Cadastros.Received(2).ListarEncerradasAsync(
            _apoio.Processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        await _apoio.Cenario.Cadastros.Received(1).ListarEncerradasAsync(_apoio.Processo,
            Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_edital.Hetero[0].Id) && ids.Contains(_edital.Recursos[0].Id)),
            Arg.Any<CancellationToken>());
        await _apoio.Cenario.Formas.DidNotReceiveWithAnyArgs().TravarAsync(default, default, default);
    }

    [Fact(DisplayName = "Sem configuração vigente, o recurso não tem banca disponível")]
    public async Task LerAsync_SemVigente_NaoApresentaBancas()
    {
        JulgamentoDeRecurso julgamento = _apoio.Cenario.Aberto();
        List<RecursoComSituacao> resultado = await LerAsync(julgamento);
        resultado.Should().ContainSingle().Which.BancasForaDeChamada.Should().BeEmpty();
        resultado[0].Opcoes.PodeEncaminhar.Should().BeFalse();
        await _apoio.Cenario.Cadastros.DidNotReceiveWithAnyArgs().ListarEncerradasAsync(default, default!, default);
    }

    private JulgamentoDeRecurso PrepararChamada()
    {
        _apoio.Convocar(_apoio.Chamada, _edital.Publicar(_apoio.Habilitacao));
        Guid avaliacao = Guid.CreateVersion7();
        BancaDeTeste banca = new(_edital.Hetero[0].Id);
        DesignacaoNaBanca pessoa = banca.Titular("pessoa_avaliadora", FuncaoNaBanca.Presidencia);
        _apoio.Cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), _edital.Hetero[0].Id, avaliacao, null, _apoio.Inscricao)]);
        _apoio.Cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(
            new[] { (Id: avaliacao, Pessoa: pessoa.Pessoa) }.ToLookup(static item => item.Id, static item => item.Pessoa));
        return _apoio.ComRecurso(_edital.Heteroidentificacao.Id, TipoMotivoDeDecisao.Heteroidentificacao);
    }

    private async Task<List<RecursoComSituacao>> LerAsync(JulgamentoDeRecurso julgamento)
    {
        Devolver(julgamento);
        return (await Criar().LerAsync(julgamento.ProcessoSeletivoId, [DaPagina(julgamento)], CancellationToken.None)).ToList();
    }

    private void Devolver(params JulgamentoDeRecurso[] julgamentos) =>
        _apoio.Cenario.Julgamentos.ListarParaEncaminharAsync(default, default!, default).ReturnsForAnyArgs(julgamentos);

    private SituacaoDosRecursosSemBanca Criar()
    {
        CenarioDoEncaminhamento cenario = _apoio.Cenario;
        ConfiguracaoVigenteDoProcesso daChamada = new(cenario.Processos, cenario.LeitorDaChamada);
        DistribuicaoDoRecursoDeChamada distribuicao = new(new BancasDoRecursoDaChamada(cenario.Convocacoes, daChamada), cenario.Formas, cenario.Aptidao);
        DestinoForaDeChamada destino = new(Substitute.For<IPrazoDeRecursoRepository>(),
            new ConfiguracaoVigenteDoProcesso(cenario.Processos, new EnvelopeCodec()));
        return new(cenario.Julgamentos, distribuicao, destino, cenario.Cadastros, cenario.Relogio);
    }

    private static RecursoQueAguardaBanca DaPagina(JulgamentoDeRecurso julgamento) => new()
    {
        JulgamentoId = julgamento.Id,
        InscricaoId = julgamento.InscricaoId,
        ChamadaId = julgamento.ChamadaId,
        TipoFaseOrigemId = null,
        EtapaProcessoId = null,
        TipoDeDecisao = julgamento.Contestada.TipoDeDecisao,
        ApresentadoEm = Fim,
    };
}
