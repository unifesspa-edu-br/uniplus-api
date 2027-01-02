namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A devolução da pré-análise pela presidência da banca de análise. O cadastro do cenário é o da análise; a pré-análise é de outra
/// banca, na mesma convocação. Dados fictícios.
/// </summary>
public sealed class DevolucaoDaPreAnaliseTests
{
    private const string Justificativa = "O pedido de reenvio precisa ser revisto.";
    private const string Habilitacao = "HABILITACAO";
    private const string Saude = "SAUDE";

    private static readonly DateTimeOffset Instante = CenarioDoParecerDeTeste.Instante;
    private static readonly PessoaDaBanca Presidencia = new("emissor-de-teste", "presidencia");
    private static readonly PessoaDaBanca PreAnalista = new("emissor-de-teste", "pre-analista");

    private readonly CenarioDoParecerDeTeste _cenario = new();
    private readonly BancaDaEtapa _banca = BancaDePreAnaliseDeTeste.Criar();
    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly Guid _escolhaDaListaId = Guid.CreateVersion7();
    private readonly DesignacaoNaBanca _designacao;
    private readonly EncaminhamentoDaConvocacao _encaminhamento;
    private readonly AvaliacaoDaConvocacao _preAnalise;
    private readonly ConclusaoDaPreAnalise _conclusao;

    public DevolucaoDaPreAnaliseTests()
    {
        _designacao = DesignacaoNaBanca.Criar(_banca.Id, PreAnalista, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);
        _encaminhamento = Encaminhar();
        _preAnalise = AvaliacaoDaConvocacao.Do(_encaminhamento);
        _preAnalise.Assumir(_designacao, Instante);
        _conclusao = BancaDePreAnaliseDeTeste.Concluir(_preAnalise, _designacao, Instante);
        PrepararLeituras();
        PrepararCifra();
        Publicar(new FormularioPedidoDeTeste(Habilitacao, Instante.AddDays(5)));
    }

    [Fact]
    public async Task Devolver_PreAnaliseConcluida_GravaADevolucaoEORascunhoComALista()
    {
        Result<PreAnaliseDevolvidaDto> devolvida = await DevolverAsync();

        devolvida.Value.Should().Be(new PreAnaliseDevolvidaDto(_preAnalise.Id, Instante,
            RevisaoDoCadastro.ETagDe(CenarioDoParecerDeTeste.VersaoDaLinha, [], null)));
        _preAnalise.SituacaoDaPreAnalise.Should().BeNull();
        _cenario.Avaliacoes.Received(1).AdicionarReabertura(Arg.Is<ReaberturaDaPreAnalise>(reabertura =>
            reabertura.ConclusaoId == _conclusao.Id && reabertura.RegistradaPorContaId == "presidencia" && reabertura.Justificativa != null));
        await _cenario.Cifrador.Received(1).CifrarAsync(
            Arg.Is<ConteudoDoRascunho>(rascunho => rascunho.EscolhaDaListaId == _escolhaDaListaId), Arg.Any<CancellationToken>());
        _cenario.Rascunhos.Received(1).Adicionar(Arg.Any<RascunhoDaConferencia>());
    }

    [Fact]
    public async Task Devolver_TravaOProcessoAsDuasBancasADesignacaoEAPreAnalise()
    {
        Guid[] bancas = [.. new[] { _cenario.Ato.Vinculos.BancaId, _banca.Id }.Order()];

        await DevolverAsync();

        Received.InOrder(() =>
        {
            _ = _cenario.Processos.TravarParaLeituraAsync(_encaminhamento.ProcessoSeletivoId, Arg.Any<CancellationToken>());
            _ = _composicoes.TravarParaDecidirAsync(_encaminhamento.ProcessoSeletivoId, bancas[0], Arg.Any<CancellationToken>());
            _ = _composicoes.TravarParaDecidirAsync(_encaminhamento.ProcessoSeletivoId, bancas[1], Arg.Any<CancellationToken>());
            _ = _cenario.Designacoes.TravarDaPessoaAsync(_cenario.Ato.Vinculos.BancaId, Presidencia, Arg.Any<CancellationToken>());
            _ = _cenario.Avaliacoes.TravarAsync(_preAnalise.Id, _banca.Id, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Devolver_UmFormularioEncerradoEOutroAberto_Aceita()
    {
        Publicar(new(Habilitacao, Instante.AddHours(-1)), new FormularioPedidoDeTeste(Saude, Instante.AddDays(1)));

        (await DevolverAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Devolver_UmFormularioEncerradoEOutroSemFim_Aceita()
    {
        Publicar(new(Habilitacao, Instante.AddHours(-1)), new FormularioPedidoDeTeste(Saude));

        (await DevolverAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Devolver_TodosOsFormulariosEncerrados_Recusa()
    {
        Publicar(new(Habilitacao, Instante.AddHours(-2)), new FormularioPedidoDeTeste(Saude, Instante.AddHours(-1)));

        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync();

        recusada.Errors.Select(static erro => (erro.Error.Code, erro.Error.Message)).Should().Equal((PreAnaliseErrorCodes.PrazoEncerrado,
            "O prazo de envio terminou em todos os formulários que a pré-análise confere, e ela não pode mais ser devolvida."));
        NadaFoiGravado();
    }

    [Theory]
    [InlineData("resultado publicado", AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado)]
    [InlineData("reaberta", PreAnaliseErrorCodes.NaoConcluida)]
    [InlineData("em andamento", PreAnaliseErrorCodes.NaoConcluida)]
    [InlineData("quem concluiu saiu", PreAnaliseErrorCodes.QuemConcluiuForaDeExercicio)]
    [InlineData("quem concluiu tem outra designação", PreAnaliseErrorCodes.QuemConcluiuForaDeExercicio)]
    [InlineData("inscrição cancelada", InscricaoErrorCodes.InscricaoCancelada)]
    [InlineData("versão antiga", AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou)]
    [InlineData("retirada durante a espera", AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada)]
    public async Task Devolver_ComImpedimento_RecusaSemGravar(string impedimento, string codigo)
    {
        Impedir(impedimento);

        Codigos(await DevolverAsync()).Should().Equal(codigo);
        NadaFoiGravado();
    }

    [Fact]
    public async Task Devolver_SemInformarAVersao_ExigeAPrecondicao()
    {
        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync(precondicao: PrecondicaoIfMatch.Curinga);

        Codigos(recusada).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoRequerida);
        NadaFoiGravado();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("longa")]
    public async Task Devolver_JustificativaForaDoTamanho_RecusaNoCampoSemGravar(string? justificativa)
    {
        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync(
            justificativa == "longa" ? new string('a', 501) : justificativa);

        recusada.Errors.Select(static erro => erro.Field).Should().Equal("justificativa");
        NadaFoiGravado();
    }

    [Fact]
    public async Task Devolver_ComTudoRecusado_RespondeTodasAsRecusasNaOrdem()
    {
        RecusarTudo();

        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync(" ", PrecondicaoIfMatch.DeTags(["\"antiga\""]));

        recusada.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Take(6).Should().Equal(
            (null, AtoDaBancaErrorCodes.ConfiguracaoMudou),
            (null, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado),
            (null, PreAnaliseErrorCodes.PrazoEncerrado),
            (null, PreAnaliseErrorCodes.QuemConcluiuForaDeExercicio),
            (null, InscricaoErrorCodes.InscricaoCancelada),
            (null, AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou));
        recusada.Errors.Skip(6).Select(static erro => erro.Field).Should().Equal("justificativa");
    }

    [Fact]
    public async Task Devolver_SemConclusaoEmVigor_NaoConferePrazoNemQuemConcluiu()
    {
        RecusarTudo();
        Impedir("reaberta");

        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync(precondicao: PrecondicaoIfMatch.DeTags(["\"antiga\""]));

        Codigos(recusada).Should().Equal(AtoDaBancaErrorCodes.ConfiguracaoMudou, AvaliacaoDaConvocacaoErrorCodes.ResultadoPublicado,
            PreAnaliseErrorCodes.NaoConcluida, InscricaoErrorCodes.InscricaoCancelada,
            AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);
    }

    [Theory]
    [InlineData("análise")]
    [InlineData("pré-análise")]
    public async Task Devolver_BancaEncerrada_RecusaSozinha(string encerrada)
    {
        RecusarTudo();
        Encerrar(encerrada == "análise" ? _cenario.Ato.Vinculos.BancaId : _banca.Id);

        Result<PreAnaliseDevolvidaDto> recusada = await DevolverAsync(" ");

        Codigos(recusada).Should().Equal(CadastroDaBancaErrorCodes.BancaEncerrada);
        NadaFoiGravado();
    }

    [Fact]
    public async Task Devolver_QuemDeixouDeConduzirDuranteAEspera_RecusaSozinho()
    {
        RecusarTudo();
        _cenario.DecidirAcesso(ResultadoDoAcesso.Negado);

        Codigos(await DevolverAsync(" ")).Should().Equal(AtoDaBancaErrorCodes.DesignacaoMudou);
        NadaFoiGravado();
    }

    [Fact]
    public async Task Devolver_ConflitoAoSalvar_DevolveAPrecondicaoEDescartaOQueNaoSalvou()
    {
        _cenario.Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new DbUpdateConcurrencyException("xmin"));

        Codigos(await DevolverAsync()).Should().Equal(AvaliacaoDaConvocacaoErrorCodes.PrecondicaoFalhou);

        _cenario.Unidade.Received(1).DescartarAlteracoesNaoSalvas();
    }

    [Fact]
    public async Task Preparar_ConclusaoComParecerPreliminar_OLevaAoRascunho()
    {
        ConclusaoDaPreAnalise conclusao = ComParecerPreliminar();
        Guid motivo = Guid.CreateVersion7();
        _cenario.Cifrador.DecifrarMarcacoesAsync(conclusao.Id, conclusao.Marcacoes, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDasMarcacoes(conclusao.Id, null, []));
        _cenario.Cifrador.DecifrarParecerPreliminarAsync(conclusao.Id, conclusao.ParecerPreliminar!, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDoParecerPreliminar(conclusao.Id, motivo, "Parecer fictício."));

        await new RascunhoDaPreAnaliseConcluida(_cenario.Cifrador).PrepararAsync(conclusao, CancellationToken.None);

        await _cenario.Cifrador.Received(1).CifrarAsync(Arg.Is<ConteudoDoRascunho>(rascunho =>
            rascunho.ParecerPreliminar == new ParecerPreliminarDoRascunho(motivo, "Parecer fictício.")), Arg.Any<CancellationToken>());
    }

    private ConclusaoDaPreAnalise ComParecerPreliminar()
    {
        AvaliacaoDaConvocacao outra = AvaliacaoDaConvocacao.Do(_encaminhamento);
        outra.Assumir(_designacao, Instante);
        ConclusaoCifrada cifrada = new(Guid.CreateVersion7(), ConteudoCifradoDasMarcacoes.Reidratar([2]),
            ConteudoCifradoDoParecer.Reidratar([3]), [], []);
        return outra.ConcluirPreAnalise(_designacao, cifrada, [Guid.CreateVersion7()], null, Instante).Value!;
    }

    [Fact]
    public void Comando_ImpressaoPadrao_NaoTrazAJustificativa()
    {
        DevolverPreAnaliseCommand comando = new(_encaminhamento.ProcessoSeletivoId, _cenario.Ato, _cenario.Avaliacao.Id, _preAnalise.Id,
            PrecondicaoIfMatch.Curinga, Justificativa);

        comando.ToString().Should().Be(nameof(DevolverPreAnaliseCommand));
    }

    private static IEnumerable<string> Codigos(Result<PreAnaliseDevolvidaDto> resultado) =>
        resultado.Errors.Select(static erro => erro.Error.Code);

    private void NadaFoiGravado()
    {
        _cenario.Avaliacoes.DidNotReceiveWithAnyArgs().AdicionarReabertura(default!);
        _cenario.Rascunhos.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    private EncaminhamentoDaConvocacao Encaminhar()
    {
        EncaminhamentoDaConvocacao daAnalise = _cenario.Encaminhamento;
        return EncaminhamentoDaConvocacao.Criar(
            new(daAnalise.ChamadaId, NumeroDaChamada.Criar(1).Value!, daAnalise.ProcessoSeletivoId, daAnalise.VersaoConfiguracaoId),
            new(daAnalise.ConvocacaoId, daAnalise.InscricaoId, "AC"), _banca.Id, _banca.Id, Instante);
    }

    private void PrepararLeituras()
    {
        _cenario.Avaliacoes.ObterUltimaConclusaoAsync(_preAnalise.Id, Arg.Any<CancellationToken>()).Returns(_conclusao);
        _cenario.Avaliacoes.ObterNaBancaAsync(_preAnalise.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns(new CadastroNaBanca(
            _preAnalise, _encaminhamento.VersaoConfiguracaoId, _encaminhamento.ChamadaId, _encaminhamento.ConvocacaoId,
            _encaminhamento.InscricaoId));
        _cenario.Avaliacoes.ObterVersaoDaLinha(_preAnalise).Returns(CenarioDoParecerDeTeste.VersaoDaLinha);
        _cenario.Designacoes.ObterEmExercicioAsync(_banca.Id, PreAnalista, Instante, Arg.Any<CancellationToken>()).Returns(_designacao);
    }

    private void PrepararCifra()
    {
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDaDevolucao>(), Arg.Any<CancellationToken>())
            .Returns(TextoSensivelCifrado.Reidratar([9]));
        _cenario.Cifrador.DecifrarMarcacoesAsync(_conclusao.Id, _conclusao.Marcacoes, Arg.Any<CancellationToken>())
            .Returns(new ConteudoDasMarcacoes(_conclusao.Id, _escolhaDaListaId, []));
        _cenario.Cifrador.CifrarAsync(Arg.Any<ConteudoDoRascunho>(), Arg.Any<CancellationToken>())
            .Returns(ConteudoCifradoDaConferencia.Reidratar([9]));
    }

    private void Publicar(params FormularioPedidoDeTeste[] formularios) => BancaDePreAnaliseDeTeste.PublicarNaConvocacao(
        (_processos, _codecs, _convocacoes), _encaminhamento, _banca, formularios);

    private void Impedir(string impedimento) => Impedimentos()[impedimento]();

    private Dictionary<string, Action> Impedimentos() => new(StringComparer.Ordinal)
    {
        ["resultado publicado"] = _cenario.PublicarResultado,
        ["reaberta"] = () => _preAnalise.Reabrir(_designacao, _conclusao, Instante),
        ["em andamento"] = AindaNaoConcluida,
        ["quem concluiu saiu"] = () => FicarEmExercicio(null),
        ["quem concluiu tem outra designação"] = () => FicarEmExercicio(
            DesignacaoNaBanca.Criar(_banca.Id, PreAnalista, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante)),
        ["inscrição cancelada"] = _cenario.CancelarAInscricao,
        ["retirada durante a espera"] = () => _cenario.Avaliacoes
            .ObterNaBancaAsync(_preAnalise.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns((CadastroNaBanca?)null),
        ["versão antiga"] = () => _cenario.Avaliacoes.ObterVersaoDaLinha(_preAnalise).Returns(CenarioDoParecerDeTeste.VersaoDaLinha + 1),
    };

    private void AindaNaoConcluida()
    {
        AvaliacaoDaConvocacao emAndamento = AvaliacaoDaConvocacao.Do(_encaminhamento);
        emAndamento.Assumir(_designacao, Instante);
        _cenario.Avaliacoes.ObterNaBancaAsync(_preAnalise.Id, _banca.Id, Arg.Any<CancellationToken>()).Returns(new CadastroNaBanca(
            emAndamento, _encaminhamento.VersaoConfiguracaoId, _encaminhamento.ChamadaId, _encaminhamento.ConvocacaoId,
            _encaminhamento.InscricaoId));
        _cenario.Avaliacoes.ObterVersaoDaLinha(emAndamento).Returns(CenarioDoParecerDeTeste.VersaoDaLinha);
    }

    private void FicarEmExercicio(DesignacaoNaBanca? designacao) =>
        _cenario.Designacoes.ObterEmExercicioAsync(_banca.Id, PreAnalista, Instante, Arg.Any<CancellationToken>()).Returns(designacao);

    private void RecusarTudo()
    {
        _cenario.EntrarEmVigorOutraVersao();
        _cenario.PublicarResultado();
        _cenario.CancelarAInscricao();
        Publicar(new FormularioPedidoDeTeste(Habilitacao, Instante.AddHours(-1)));
        FicarEmExercicio(null);
    }

    private void Encerrar(Guid bancaId) => _cenario.Cadastros.ListarEncerradasAsync(_encaminhamento.ProcessoSeletivoId,
            Arg.Is<IReadOnlyCollection<Guid>>(pedidas => pedidas.SequenceEqual(new[] { bancaId })), Arg.Any<CancellationToken>())
        .Returns(new HashSet<Guid> { bancaId });

    private Task<Result<PreAnaliseDevolvidaDto>> DevolverAsync(
        string? justificativa = Justificativa, PrecondicaoIfMatch? precondicao = null)
    {
        DevolverPreAnaliseCommand comando = new(_encaminhamento.ProcessoSeletivoId, _cenario.Ato, _cenario.Avaliacao.Id, _preAnalise.Id,
            precondicao ?? PrecondicaoIfMatch.DeTags([RevisaoDoCadastro.ETagDe(CenarioDoParecerDeTeste.VersaoDaLinha, [], null)]),
            justificativa);
        CadastroRecebido recebido = new(_preAnalise, _encaminhamento);
        return Devolucao().DevolverAsync(comando, new(recebido, _banca, "Banca de pré-análise"), CancellationToken.None);
    }

    private DevolucaoDaPreAnalise Devolucao()
    {
        PreparoDaDevolucaoDaPreAnalise preparo = new(new(_cenario.Cifrador), _cenario.Avaliacoes, new(_cenario.Cifrador));
        ConferenciaDaDevolucaoDaPreAnalise conferencia = new(_cenario.SituacaoDaBanca(), new(_cenario.Inscricoes), _cenario.Avaliacoes,
            _cenario.Designacoes, new(_convocacoes, _processos, _codecs), _cenario.Cadastros);
        TravasDoCadastro travas = new(_cenario.Processos, _composicoes, _cenario.Designacoes, _cenario.Avaliacoes);
        return new(preparo, travas, _cenario.Verificador, conferencia,
            new(_cenario.Avaliacoes, _cenario.Rascunhos, _cenario.Unidade), _cenario.Avaliacoes, Autoria());
    }

    private static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns(Presidencia.Emissor);
        usuario.UserId.Returns(Presidencia.ContaId);
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(Instante);
        return new(usuario, relogio);
    }
}
