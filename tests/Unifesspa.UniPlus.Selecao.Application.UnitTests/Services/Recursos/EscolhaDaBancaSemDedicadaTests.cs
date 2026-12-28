namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EscolhaDaBancaSemDedicadaTests
{
    [Fact(DisplayName = "A própria banca recebe o recurso mesmo sendo a última e tendo maior carga")]
    public async Task PropriaBanca_ComMaiorCargaEUltima_EscolheADoParecer()
    {
        CenarioSemBancaDedicada cenario = new(3, BancaQueJulgaORecurso.PropriaBanca);
        cenario.Parecer(2);
        cenario.Cargas(0, 1, 9);
        await cenario.EncaminharAsync();
        cenario.Escolhida().Should().Be(cenario.Bancas[2].Id);
    }

    [Fact(DisplayName = "A própria banca encerrada não passa o recurso a outra")]
    public async Task PropriaBanca_Encerrada_Aguarda()
    {
        CenarioSemBancaDedicada cenario = new(2, BancaQueJulgaORecurso.PropriaBanca);
        cenario.Parecer(1);
        cenario.Encerradas(1);
        await cenario.EncaminharAsync();
        cenario.Aguardar("nenhuma banca apta");
    }

    [Fact(DisplayName = "A própria banca impedida não passa o recurso a outra")]
    public async Task PropriaBanca_Impedida_Aguarda()
    {
        CenarioSemBancaDedicada cenario = new(2, BancaQueJulgaORecurso.PropriaBanca);
        cenario.Parecer(1);
        cenario.ImpedirQuemAvaliou(1);
        await cenario.EncaminharAsync();
        cenario.Aguardar("nenhuma banca apta");
    }

    [Fact(DisplayName = "Outra banca da análise recebe o recurso pela menor carga")]
    public async Task OutraBanca_ComVarias_EscolheAMenorCarga()
    {
        CenarioSemBancaDedicada cenario = new(3, BancaQueJulgaORecurso.OutraBancaDaAnalise);
        cenario.Parecer(0);
        cenario.Cargas(0, 5, 1);
        await cenario.EncaminharAsync();
        cenario.Escolhida().Should().Be(cenario.Bancas[2].Id);
    }

    [Fact(DisplayName = "Outra banca da análise com apenas a do parecer aguarda banca apta")]
    public async Task OutraBanca_ComApenasADoParecer_Aguarda()
    {
        CenarioSemBancaDedicada cenario = new(1, BancaQueJulgaORecurso.OutraBancaDaAnalise);
        cenario.Parecer(0);
        await cenario.EncaminharAsync();
        cenario.Aguardar("nenhuma banca apta");
    }

    [Fact(DisplayName = "Sem declaração, a primeira outra banca apta recebe o recurso mesmo com maior carga")]
    public async Task SemDeclaracao_ComOutras_EscolhePelaOrdem()
    {
        CenarioSemBancaDedicada cenario = new(3, null);
        cenario.Parecer(0);
        cenario.Cargas(0, 9, 1);
        await cenario.EncaminharAsync();
        cenario.Escolhida().Should().Be(cenario.Bancas[1].Id);
    }

    [Fact(DisplayName = "Sem declaração e com uma banca, a banca do parecer julga")]
    public async Task SemDeclaracao_ComUmaBanca_EscolheADoParecer()
    {
        CenarioSemBancaDedicada cenario = new(1, null);
        cenario.Parecer(0);
        await cenario.EncaminharAsync();
        cenario.Escolhida().Should().Be(cenario.Bancas[0].Id);
    }

    [Fact(DisplayName = "Sem parecer e com uma banca, ela julga o recurso")]
    public async Task SemParecer_ComUmaBanca_EscolheAUnica()
    {
        CenarioSemBancaDedicada cenario = new(1, null);
        cenario.SemEnvio();
        await cenario.EncaminharAsync();
        cenario.Escolhida().Should().Be(cenario.Bancas[0].Id);
    }

    [Fact(DisplayName = "Sem parecer e com várias bancas, o recurso aguarda destino")]
    public async Task SemParecer_ComVariasBancas_Aguarda()
    {
        CenarioSemBancaDedicada cenario = new(2, null);
        cenario.SemEnvio();
        await cenario.EncaminharAsync();
        cenario.Aguardar("destino não definido");
    }

    [Fact(DisplayName = "Com parecer desconhecido e banca apta, o recurso aguarda a identificação de quem avaliou")]
    public async Task ParecerDesconhecido_ComBancaApta_Aguarda()
    {
        CenarioSemBancaDedicada cenario = new(2, null);
        await cenario.EncaminharAsync();
        cenario.Aguardar("falta saber quem avaliou a pessoa");
    }
}

internal sealed class CenarioSemBancaDedicada
{
    private readonly CenarioDoEncaminhamento _cenario = new();
    private readonly HabilitacaoComRecursoDeTeste _habilitacao = new();
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _inscricao = Guid.CreateVersion7();
    private readonly Guid _chamada = Guid.CreateVersion7();
    private readonly Guid _avaliacao = Guid.CreateVersion7();
    private readonly JulgamentoDeRecurso _julgamento;

    internal CenarioSemBancaDedicada(int quantidade, BancaQueJulgaORecurso? declaracao)
    {
        Bancas = [.. Enumerable.Range(0, quantidade).Select(numero =>
            BancasDaChamadaDeTeste.Banca($"documental_{numero}", TipoDeBanca.AnaliseDocumental))];
        foreach (BancaDaEtapa banca in Bancas) { banca.DeclararBancaQueJulgaORecurso(declaracao); }
        ConfiguracaoPublicada configuracao = _habilitacao.PublicarSemBancaDeRecurso(Bancas);
        Preparar(configuracao);
        _cenario.ModoAutomatico();
        _julgamento = JulgamentoDeRecurso.Abrir(_processo, _inscricao,
            DecisaoContestada.Criar(LugarDaDecisao.DaEtapa(_habilitacao.Documental), TipoMotivoDeDecisao.AnaliseDocumental, null, _chamada),
            _cenario.Relogio.GetUtcNow());
        _cenario.Recorrer(_julgamento, RecursoContraAClassificacaoDoPsr.Fim, Guid.CreateVersion7());
    }

    internal BancaDaEtapa[] Bancas { get; }

    internal void Parecer(int indice)
    {
        _cenario.Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(
            [new AvaliacaoNaAnalise(Guid.CreateVersion7(), Bancas[0].Id, _avaliacao, null, _inscricao)]);
        _cenario.Avaliacoes.ObterUltimoRegistradoAsync(default!, default).ReturnsForAnyArgs(
            new UltimoParecer(Guid.CreateVersion7(), _avaliacao, Guid.CreateVersion7(), Bancas[indice].Id, _cenario.Relogio.GetUtcNow()));
    }

    internal void ImpedirQuemAvaliou(int indice)
    {
        BancaDeTeste banca = new(Bancas[indice].Id);
        DesignacaoNaBanca pessoa = banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        banca.Titular("integrante");
        Bancas[indice].DeclararImpedimentoDeQuemAvaliou(true);
        _cenario.Composicoes.ObterDaBancaAsync(Bancas[indice].Id, Arg.Any<CancellationToken>()).Returns(banca.Composicao);
        _cenario.Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(
            new[] { (Id: _avaliacao, Pessoa: pessoa.Pessoa) }.ToLookup(static item => item.Id, static item => item.Pessoa));
    }

    internal void Cargas(params int[] cargas) => _cenario.Julgamentos.ContarSemDecisaoPorBancaAsync(default, default!, default)
        .ReturnsForAnyArgs(Bancas.Select((banca, indice) => (banca.Id, Carga: cargas[indice]))
            .ToDictionary(static item => item.Id, static item => item.Carga));

    internal void Encerradas(params int[] indices) => _cenario.Encerradas([.. indices.Select(indice => Bancas[indice].Id)]);

    internal void SemEnvio() => _cenario.Resultados.NaoConcluiuOEnvioAsync(default, default, default).ReturnsForAnyArgs(true);

    internal Task EncaminharAsync() => _cenario.EncaminharAsync(_julgamento);

    internal async Task<DecisaoDoEncaminhamentoDaChamada> DecidirAsync()
    {
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));
        DistribuicaoDoRecursoDeChamada distribuicao = new(leitura, _cenario.Formas, _cenario.Aptidao);
        Dictionary<JulgamentoDeRecurso, BancasDoRecurso?> reunidas = await distribuicao.ReunirAsync([_julgamento], CancellationToken.None);
        return (await distribuicao.DecidirAsync(_processo, reunidas, CancellationToken.None))[_julgamento];
    }

    internal void Modo(FormaDeEncaminhamento forma) => _cenario.Modo(new FormaEmVigor(forma, 1));

    /// <summary>A situação do recurso como a relação dos que aguardam banca a lê.</summary>
    internal async Task<RecursoDeChamadaParaAUnidade> LerParaConsultaAsync()
    {
        BancasDoRecursoDaChamada leitura = new(_cenario.Convocacoes, new ConfiguracaoVigenteDoProcesso(_cenario.Processos, _cenario.LeitorDaChamada));
        DistribuicaoDoRecursoDeChamada distribuicao = new(leitura, _cenario.Formas, _cenario.Aptidao);
        return (await distribuicao.LerParaConsultaAsync(_processo, [_julgamento], CancellationToken.None))[_julgamento];
    }

    internal Guid? Escolhida() => _julgamento.EncaminhamentoAtual?.BancaId;

    internal void Aguardar(string motivo)
    {
        _julgamento.Encaminhamentos.Should().BeEmpty();
        _cenario.Logger.Registros.Select(static registro => registro.Propriedades.Single(static propriedade => propriedade.Key == "Motivo").Value)
            .Should().Equal(motivo);
    }

    private void Preparar(ConfiguracaoPublicada configuracao)
    {
        VersaoConfiguracao versao = RecursoContraAClassificacaoDoPsr.Edital(_processo, CenarioDoRecurso.BytesDoEdital(CenarioDoRecurso.Psr));
        EnvelopeReidratado lido = new EnvelopeCodec().Reidratar(versao).Value!;
        _cenario.Processos.ObterVersaoDoProcessoAsync(_processo, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
        _cenario.LeitorDaChamada.LeAVersao(Arg.Any<string>()).Returns(true);
        _cenario.LeitorDaChamada.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(
            configuracao, lido.Dados, lido.HashDocumento, lido.FusoHorario, lido.Retificacao, lido.Conformidade, lido.DadosDeCatalogo)));
        Convocar(versao.Id);
    }

    private void Convocar(Guid versao)
    {
        ConvocacaoView[] convocacoes =
        [
            new(Guid.CreateVersion7(), _chamada, _inscricao, 1, _processo, HabilitacaoComRecursoDeTeste.ChaveDaFase, versao,
                new(RecursoContraAClassificacaoDoPsr.PublicadoEm.AddDays(-5), RecursoContraAClassificacaoDoPsr.PublicadoEm.AddDays(-3)),
                new(Guid.CreateVersion7(), "LB_PPI", "Modalidade de teste")),
        ];
        _cenario.Convocacoes.DaInscricaoAsync(_inscricao, Arg.Any<CancellationToken>()).Returns(convocacoes);
        _cenario.Convocacoes.DasInscricoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(_inscricao)),
            Arg.Any<CancellationToken>()).Returns(convocacoes);
    }
}
