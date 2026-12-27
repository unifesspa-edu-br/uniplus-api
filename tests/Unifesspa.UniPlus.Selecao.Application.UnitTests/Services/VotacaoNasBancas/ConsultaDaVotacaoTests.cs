namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.VotacaoNasBancas;

using System.Text.Json;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed partial class ConsultaDaVotacaoTests
{
    [Fact]
    public async Task Consultar_VotacaoAberta_APresidenciaNaoRecebeVotoNemResultado()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().SemOVotoDaPresidenciaAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        (votacao.Situacao.Codigo, votacao.VotosRegistrados, votacao.Faltam, votacao.VotacaoAnteriorSemDecisao)
            .Should().Be(("ABERTA", 2, 0, null));
        votacao.Lugares.Select(static lugar => (lugar.Funcao.Codigo, lugar.SouEu)).Should().Equal(
            ("PRESIDENCIA", true), ("VICE_PRESIDENCIA", false), ("INTEGRANTE", false));
        string resposta = JsonSerializer.Serialize(votacao, JsonSerializerOptions.Web);
        resposta.Should().NotContainAny(
            "\"observacoes\"", "\"apuracao\"", "\"meuVoto\"", "\"sentido\"", "\"votou\"", "FAVORAVEL", "ileg");
    }

    [Fact]
    public async Task Consultar_VotacaoAberta_QuemVotouRecebeSoOProprioVoto()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().SemOVotoDaPresidenciaAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Integrante);

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        votacao.MinhaParticipacao.MeuVoto!.Sentido.Codigo.Should().Be("DESFAVORAVEL");
        votacao.MinhaParticipacao.MeuVoto.Observacao.Should().Be("O documento está ilegível.");
        votacao.MinhaParticipacao.PodeVotar.Should().BeTrue();
        votacao.Observacoes.Should().BeNull();
        votacao.Apuracao.Should().BeNull();
        JsonSerializer.Serialize(votacao, JsonSerializerOptions.Web).Should().NotContain("\"FAVORAVEL\"");
    }

    [Fact]
    public async Task Consultar_ParecerDevolvido_AbreNovaVotacaoSemDizerQueAAnteriorFicouSemDecisao()
    {
        (CenarioDeVotacaoDeTeste caso, _) = await RegistroDoParecerDaVotacaoTests.ComParecerAsync();
        (await caso.Cenario.Atos.DevolverAsync(caso.Cadastro)).IsSuccess.Should().BeTrue();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Integrante);

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        (votacao.Situacao.Codigo, votacao.NumeroDaVotacao, votacao.VotosRegistrados, votacao.VotacaoAnteriorSemDecisao)
            .Should().Be(("ABERTA", 2, 0, null));
        votacao.Apuracao.Should().BeNull();
    }

    [Theory]
    [InlineData("FAVORAVEL")]
    [InlineData("DESFAVORAVEL")]
    public async Task Consultar_DoisVotosSemAPresidencia_DizQueOEncerramentoEsperaOVotoDela(string daVice)
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().SemOVotoDaPresidenciaAsync(daVice);
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        votacao.MinhaParticipacao.PodeEncerrar.Should().BeFalse();
        votacao.MinhaParticipacao.ImpedimentosDoEncerramento.Select(static impedimento => impedimento.Codigo)
            .Should().Equal(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar);
    }

    [Fact]
    public async Task Consultar_DoisVotosSemAPresidencia_ARespostaInteiraEIgualComVotosIguaisOuDivididos()
    {
        string iguais = await TudoOQueSeVeAsync(daVice: "DESFAVORAVEL");
        string divididos = await TudoOQueSeVeAsync(daVice: "FAVORAVEL");

        iguais.Should().Be(divididos)
            .And.Contain(VotacaoDaBancaErrorCodes.VotosInsuficientesParaEncerrar).And.Contain(VotacaoDaBancaErrorCodes.EmCurso);
    }

    [Fact]
    public async Task Consultar_VotacaoDecidida_QuemConduzRecebeOPlacarEAsObservacoesPorSentido()
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync();

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        ApuracaoDaVotacaoDto apuracao = votacao.Apuracao!;
        (votacao.Situacao.Codigo, apuracao.Sentido.Codigo, apuracao.Favoraveis, apuracao.Desfavoraveis)
            .Should().Be(("AGUARDA_PARECER", "DESFAVORAVEL", 0, 2));
        votacao.Observacoes!.Favoraveis.Should().BeEmpty();
        votacao.Observacoes.Desfavoraveis.Should().Equal("O documento está ilegível.", "O documento está ilegível.");
    }

    [Fact]
    public async Task Consultar_VotacaoDecidida_QuemNaoConduzRecebeSoOPlacarEOProprioVoto()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            CenarioDeVotacaoDeTeste.BancaQueVota(3, "MAIORIA_SIMPLES", "VOTO_DA_PRESIDENCIA", "TODOS_OS_TITULARES"),
            PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);
        await VotarComObservacaoAsync(caso, caso.Cenario.Atos.Presidencia, "Nota da primeira pessoa.");
        await VotarComObservacaoAsync(caso, caso.Cenario.Atos.Vice, "Nota da segunda pessoa.");
        await VotarComObservacaoAsync(caso, caso.Cenario.Atos.Integrante, "Nota de quem consulta.");

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        (votacao.Apuracao!.Favoraveis, votacao.Apuracao.Desfavoraveis).Should().Be((0, 3));
        votacao.Observacoes.Should().BeNull();
        string resposta = JsonSerializer.Serialize(votacao, JsonSerializerOptions.Web);
        resposta.Should().Contain("Nota de quem consulta.")
            .And.NotContainAny("\"observacoes\"", "primeira pessoa", "segunda pessoa");
    }

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia, true)]
    [InlineData(FuncaoNaBanca.VicePresidencia, true)]
    [InlineData(FuncaoNaBanca.Integrante, false)]
    public async Task Consultar_DecididaComPermissaoDeConduzir_SoAPresidenciaEOViceLeemAsObservacoes(FuncaoNaBanca funcao, bool le)
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().DecididaAsync();
        caso.Cenario.ConduzirSoNaPresidenciaOuVice();
        AtosDaVotacaoDeTeste atos = caso.Cenario.Atos;
        caso.Cenario.AtuarComo(new[] { atos.Presidencia, atos.Vice, atos.Integrante }.Single(quem => quem.FuncaoNaBanca == funcao));

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        (votacao.MinhaParticipacao.Conduz, votacao.Observacoes is not null, votacao.Apuracao is not null).Should().Be((le, le, true));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task Consultar_EmpateQueAbreOutraVotacao_NaoTrazPlacarNemObservacoesAteASeguinteDecidir(bool comVoto, int votos)
    {
        CenarioDeVotacaoDeTeste caso = await EmpatadaAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Integrante);
        if (comVoto) { (await caso.Cenario.Atos.VotarAsync(caso.Cadastro, numero: 2)).IsSuccess.Should().BeTrue(); }
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        (votacao.NumeroDaVotacao, votacao.VotosRegistrados, votacao.VotacaoAnteriorSemDecisao, votacao.Apuracao, votacao.Observacoes)
            .Should().Be((2, votos, 1, null, null));
        JsonSerializer.Serialize(votacao, JsonSerializerOptions.Web).Should().NotContain("ileg");
    }

    [Fact]
    public async Task Consultar_UnanimidadeComVotosDivididos_MostraQueValeuARegraDoEdital()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            CenarioDeVotacaoDeTeste.BancaQueVota(3, "UNANIMIDADE", null, "TODOS_OS_TITULARES", "DESFAVORAVEL"));
        await VotarAsync(caso, caso.Cenario.Atos.Presidencia, "FAVORAVEL");
        await VotarAsync(caso, caso.Cenario.Atos.Vice, "FAVORAVEL");
        await VotarAsync(caso, caso.Cenario.Atos.Integrante, "DESFAVORAVEL");

        ApuracaoDaVotacaoDto apuracao = (await ConsultarAsync(caso)).Apuracao!;

        (apuracao.Sentido.Codigo, apuracao.FormaDoResultado.Codigo, apuracao.FormaDoResultado.Rotulo)
            .Should().Be(("DESFAVORAVEL", "REGRA_SEM_UNANIMIDADE", "Regra do edital sem unanimidade"));
        (apuracao.Favoraveis, apuracao.Desfavoraveis).Should().Be((2, 1));
    }

    [Fact]
    public async Task Consultar_Lugares_SaoOsDaBancaAntesEDepoisDosVotos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        IReadOnlyList<LugarNaVotacaoDto> antes = (await ConsultarAsync(caso)).Lugares;

        VotacaoDaAvaliacaoDto decidida = await ConsultarAsync(await caso.DecididaAsync());

        antes.Select(static lugar => lugar.Funcao.Codigo).Should().Equal("PRESIDENCIA", "VICE_PRESIDENCIA", "INTEGRANTE");
        decidida.Lugares.Should().Equal(antes);
    }

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 1, 1)]
    public async Task Consultar_SuplenteCompletandoABanca_TrazUmLugarPorQuemVota(bool suplenteVota, int registrados, int faltam)
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        DesignacaoNaBanca suplente = ComSuplenteNoLugarDoViceQueExerceAPresidencia(caso.Cenario);
        await VotarAsync(caso, caso.Cenario.Atos.Integrante, "FAVORAVEL");
        if (suplenteVota) { await VotarAsync(caso, suplente, "FAVORAVEL"); }
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Integrante);

        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);

        votacao.Lugares.Select(static lugar => (lugar.Funcao.Codigo, lugar.Nome)).Should().BeEquivalentTo(
            [("VICE_PRESIDENCIA", "Pessoa vice"), ("INTEGRANTE", caso.Cenario.Atos.Integrante.Pessoa.Nome), ("INTEGRANTE", "Pessoa suplente")]);
        (votacao.VotosRegistrados, votacao.Faltam).Should().Be((registrados, faltam));
    }

    private static DesignacaoNaBanca ComSuplenteNoLugarDoViceQueExerceAPresidencia(CenarioDaConsultaDosCadastros cenario)
    {
        DesignacaoNaBanca suplente = cenario.Atos.Suplente();
        Guid banca = suplente.BancaId;
        ComposicaoDaBanca composicao = new(banca, [cenario.Atos.Integrante, cenario.Atos.Presidencia, cenario.Atos.Vice, suplente],
            [Substituicao(banca, cenario.Atos.Presidencia, cenario.Atos.Vice), Substituicao(banca, cenario.Atos.Vice, suplente)]);
        cenario.Atos.Composicoes.ObterDaBancaAsync(banca, Arg.Any<CancellationToken>()).Returns(composicao);
        return suplente;
    }

    private static SubstituicaoNaBanca Substituicao(Guid banca, DesignacaoNaBanca substituida, DesignacaoNaBanca substituta)
    {
        DateTimeOffset inicio = substituta.DesignadaEm!.Value;
        return SubstituicaoNaBanca.Criar(banca, substituida.Id, substituta.Id, PeriodoDaSubstituicao.Criar(inicio, inicio.AddDays(30)),
            substituta.Pessoa, TextoSensivelCifrado.Reidratar([1]), inicio);
    }

    [Fact]
    public async Task Consultar_ComParecerRegistrado_InformaConcluida()
    {
        (CenarioDeVotacaoDeTeste caso, _) = await RegistroDoParecerDaVotacaoTests.ComParecerAsync();

        (await ConsultarAsync(caso)).Situacao.Codigo.Should().Be("CONCLUIDA");
    }

    [Fact]
    public async Task Consultar_ResultadoPublicado_ImpedeOsTresAtos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.PublicarResultado(caso.Cadastro);

        MinhaParticipacaoDto participacao = (await ConsultarAsync(caso)).MinhaParticipacao;

        string publicado = AvaliacaoDaConvocacaoErrors.ResultadoPublicado().Code;
        participacao.ImpedimentosDoVoto.Should().Contain(impedimento => impedimento.Codigo == publicado);
        participacao.ImpedimentosDoEncerramento.Should().Contain(impedimento => impedimento.Codigo == publicado);
        participacao.ImpedimentosDoParecer.Should().Contain(impedimento => impedimento.Codigo == publicado);
        (participacao.PodeVotar, participacao.PodeEncerrar, participacao.PodeRegistrarParecer).Should().Be((false, false, false));
    }

    [Fact]
    public async Task Consultar_QuemSoConduz_NaoVotaENaoRecebeImpedimentoDeVoto()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            PermissaoSelecao.AvaliacoesConduzir, PermissaoSelecao.AvaliacoesConsultar);

        MinhaParticipacaoDto participacao = (await ConsultarAsync(caso)).MinhaParticipacao;

        (participacao.Conduz, participacao.PodeVotar).Should().Be((true, false));
        participacao.ImpedimentosDoVoto.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_QuemNaoConduz_NaoEncerraNemRecebeImpedimentosDaConducao()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            PermissaoSelecao.AvaliacoesAvaliar, PermissaoSelecao.AvaliacoesConsultar);

        MinhaParticipacaoDto participacao = (await ConsultarAsync(caso)).MinhaParticipacao;

        (participacao.Conduz, participacao.PodeEncerrar, participacao.PodeRegistrarParecer).Should().Be((false, false, false));
        participacao.ImpedimentosDoEncerramento.Should().BeEmpty();
        participacao.ImpedimentosDoParecer.Should().BeEmpty();
    }

    [Fact]
    public async Task Consultar_RegistraOAcessoUmaVezESemGravarNada()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();

        await ConsultarAsync(caso);

        await caso.Cenario.Verificador.ReceivedWithAnyArgs(1).ExigirAsync(default!, default, default);
        await caso.Cenario.Atos.Unidade.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Consultar_SemDesignacao_RespondeComoProcessoInexistenteSemLerOsVotos()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar();
        caso.Cenario.Designacao = null;

        (await caso.Cenario.Atos.ConsultarVotacaoAsync(caso.Cadastro)).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());

        await caso.Cenario.Votacoes.DidNotReceiveWithAnyArgs().ObterAsync(default, default);
    }

    /// <summary>Um voto para cada lado na banca que resolve o empate votando de novo, encerrado pela presidência.</summary>
    private static async Task<CenarioDeVotacaoDeTeste> EmpatadaAsync()
    {
        CenarioDeVotacaoDeTeste caso = CenarioDeVotacaoDeTeste.Criar(
            CenarioDeVotacaoDeTeste.BancaQueVota(2, "MAIORIA_SIMPLES", "NOVA_VOTACAO", "PRESIDENCIA_NO_QUORUM"));
        await caso.SemOVotoDaPresidenciaAsync();
        caso.Cenario.AtuarComo(caso.Cenario.Atos.Presidencia);
        (await caso.Cenario.Atos.EncerrarAsync(caso.Cadastro)).Value!.NovaVotacao.Should().Be(2);
        return caso;
    }

    // A votação, a lista e a recusa do parecer, vistas pela presidência e pela integrante, sem os identificadores.
    private static async Task<string> TudoOQueSeVeAsync(string daVice)
    {
        CenarioDeVotacaoDeTeste caso = await CenarioDeVotacaoDeTeste.Criar().SemOVotoDaPresidenciaAsync(daVice);
        caso.Cenario.Listar(caso.Cadastro);
        Guid motivo = RegistroDoParecerDaVotacaoTests.Motivo(caso);
        object[] vistas =
        [
            await VistoPorAsync(caso, caso.Cenario.Atos.Presidencia, motivo),
            await VistoPorAsync(caso, caso.Cenario.Atos.Integrante, motivo),
        ];
        return Identificador().Replace(JsonSerializer.Serialize(vistas, JsonSerializerOptions.Web), "id");
    }

    private static async Task<object> VistoPorAsync(CenarioDeVotacaoDeTeste caso, DesignacaoNaBanca quem, Guid motivo)
    {
        caso.Cenario.AtuarComo(quem);
        VotacaoDaAvaliacaoDto votacao = await ConsultarAsync(caso);
        ListaDeCadastrosDaBanca lista = (await caso.Cenario.ListarAsync()).Value!;
        Result<ParecerDaVotacaoRegistradoDto> parecer = await caso.Cenario.Atos.RegistrarParecerAsync(caso.Cadastro, motivo);
        var recusas = parecer.Errors.Select(static recusa => new { recusa.Field, recusa.Error.Code, recusa.Error.Message });
        return new { votacao, lista, recusas };
    }

    [GeneratedRegex("[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}")]
    private static partial Regex Identificador();

    private static async Task VotarAsync(CenarioDeVotacaoDeTeste caso, DesignacaoNaBanca quem, string sentido)
    {
        caso.Cenario.AtuarComo(quem);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro, sentido)).IsSuccess.Should().BeTrue();
    }

    private static async Task VotarComObservacaoAsync(CenarioDeVotacaoDeTeste caso, DesignacaoNaBanca quem, string observacao)
    {
        caso.Cenario.AtuarComo(quem);
        (await caso.Cenario.Atos.VotarAsync(caso.Cadastro, observacao: observacao)).IsSuccess.Should().BeTrue();
    }

    private static async Task<VotacaoDaAvaliacaoDto> ConsultarAsync(CenarioDeVotacaoDeTeste caso) =>
        (await caso.Cenario.Atos.ConsultarVotacaoAsync(caso.Cadastro)).Value!;
}
