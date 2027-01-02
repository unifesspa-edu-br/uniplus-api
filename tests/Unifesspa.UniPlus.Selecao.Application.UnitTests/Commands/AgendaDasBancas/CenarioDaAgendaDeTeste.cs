namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using System.Diagnostics.CodeAnalysis;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using InicioDaAnaliseDaConvocacao = Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros.InicioDaAnaliseDaConvocacao;

/// <summary>
/// A banca que declara a forma da sessão na versão que a chamada segue, anterior à vigente, e a pessoa que agenda, pela unidade, se o
/// teste não disser outra coisa. O envio dos documentos terminou em 02/02/2027, e o pedido é de 01/02. Cada teste cria as pessoas e as
/// sessões e altera só a condição que confere.
/// </summary>
internal sealed class CenarioDaAgendaDeTeste
{
    internal const string Local = "Sala 3 do prédio de teste";
    internal const string LocalDoEdital = "Auditório do edital de teste";
    internal const string LinkDaEntrevista = "https://salas.example.org/entrevista";
    internal const string LinkDaDiscussao = "https://salas.example.org/discussao";
    internal static readonly PessoaDaBanca Presidencia = new("emissor-de-teste", "presidencia");
    internal static readonly DateTimeOffset Instante = InstanteEmBelem.Em(2027, 2, 1, 12);
    internal static readonly DateTimeOffset Inicio = InstanteEmBelem.Em(2027, 2, 3, 9);
    internal static readonly DateTimeOffset Termino = InstanteEmBelem.Em(2027, 2, 3, 10);
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly DecisoesDeAcessoDeTeste _permissoes = new("presidencia", PermissaoSelecao.SessoesDaBancaConduzir, PermissaoSelecao.SessoesDaBancaAgendar,
        PermissaoSelecao.SessoesDaBancaConsultar, PermissaoSelecao.BancasIndicar);
    private readonly List<AvaliacaoNaAgenda> _pessoas = [];
    private readonly List<Guid> _chamadasPublicadas = [];
    private DateTimeOffset _fimDoEnvio;

    internal CenarioDaAgendaDeTeste(string? forma = "PRESENCIAL")
    {
        BancaDaEtapa daEtapa = BancaQueAvaliaCadastrosDeTeste.Criar();
        daEtapa.DeclararSessaoELiberacao(FormaDeclarada(forma), null);
        Banca = new(Guid.CreateVersion7(), daEtapa.Id, Guid.CreateVersion7());
        VersaoDaChamada = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(Banca.ProcessoSeletivoId);
        VersaoVigente = DivulgacaoDeTeste.VersaoSemReferenciaTemporal(Banca.ProcessoSeletivoId);
        ConfiguracaoPublicada configuracao = BancaQueAvaliaCadastrosDeTeste.Configuracao(daEtapa);
        Etapa = configuracao.Avaliacao.Etapas.Single();
        Ato = AtoNaVersao(VersaoVigente.Id);
        _permissoes.DesignadaA(Banca.BancaId);
        EntrarPor(PermissaoSelecao.SessoesDaBancaAgendar);
        PublicarAsVersoes(configuracao);
        PassarOTempoAte(Instante);
        TerminarOEnvioEm(InstanteEmBelem.Em(2027, 2, 2, 23, 59));
        PrepararLeituras();
        Composicoes.ObterParaLeituraAsync(default, default, default, default, default).ReturnsForAnyArgs(ComposicaoCompleta());
    }

    private void PublicarAsVersoes(ConfiguracaoPublicada configuracao)
    {
        DivulgacaoDeTeste.ConfigurarDivulgada(Processos, Codecs, VersaoVigente, configuracao);
        DivulgacaoDeTeste.ConfigurarVersao(Processos, Codecs, VersaoDaChamada, configuracao);
        Processos.ObterVersaoDoProcessoAsync(Banca.ProcessoSeletivoId, VersaoDaChamada.Id, Arg.Any<CancellationToken>()).Returns(VersaoDaChamada);
        DefinirVigente(VersaoVigente);
    }

    /// <summary>A etapa da banca no edital.</summary>
    internal EtapaProcesso Etapa { get; }

    /// <summary>Os registros de presença das sessões do cenário.</summary>
    internal PresencasEmMemoria Presencas { get; } = new();

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();
    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    internal ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();
    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();
    internal IChamadasPublicadasReader ChamadasPublicadas { get; } = Substitute.For<IChamadasPublicadasReader>();
    internal ICifradorDeLinkDaSala Cifrador { get; } = Substitute.For<ICifradorDeLinkDaSala>();
    internal IIntegracaoDasSalas IntegracaoDasSalas { get; } = Substitute.For<IIntegracaoDasSalas>();
    internal ICifradorDeTextoSensivel CifradorDoMotivo { get; } = Substitute.For<ICifradorDeTextoSensivel>();

    /// <summary>O motivo da remarcação que os pedidos de agendar, alterar e incluir levam; nulo, eles vão sem motivo.</summary>
    internal string? MotivoDaRemarcacao { get; set; }

    /// <summary>O motivo como o substituto da cifra o devolve.</summary>
    internal static TextoSensivelCifrado MotivoCifrado { get; } = TextoSensivelCifrado.Reidratar([9, 8, 7]);
    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();
    internal TimeProvider Relogio { get; } = Substitute.For<TimeProvider>();
    internal BancaNaChamada Banca { get; }
    internal VersaoConfiguracao VersaoDaChamada { get; }
    internal VersaoConfiguracao VersaoVigente { get; }
    internal AtoAutorizadoDaBanca Ato { get; }
    internal AcessoAAgendaDasBancas Acesso { get; private set; } = null!;
    internal IVerificadorDeAcesso Verificador => _permissoes.Verificador;
    internal IRegistroCodecsEnvelope Codecs { get; } = Substitute.For<IRegistroCodecsEnvelope>();

    internal static DadosDaSessaoNoPedido Presencial { get; } = new(Inicio, Termino, Local);
    internal static DadosDaSessaoNoPedido Videoconferencia { get; } = new(Inicio, Termino, null);

    private AtoAutorizadoDaBanca AtoNaVersao(Guid versaoId) => new(versaoId,
        new UnidadeDaFase(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId), Guid.CreateVersion7(),
        VinculosDaBanca.From(Guid.CreateVersion7(), Banca.BancaId, Etapa.Id, versaoId).Value!);

    /// <summary>Quem pede passa a ter entrado pela permissão informada.</summary>
    internal void EntrarPor(PermissaoSelecao permissao) => Acesso = new(Ato, (DecisaoPermitida)_permissoes.Decidir(
        permissao.Requisito, Ato.Recurso(Banca.ProcessoSeletivoId, permissao.Requisito.Sensibilidade).Value!));

    /// <summary>Quem pede passa a estar designado à banca, com a permissão informada, sem ainda ter entrado por ela.</summary>
    internal void Conceder(PermissaoSelecao permissao) => _permissoes.DesignadaA(Banca.BancaId).Conceder(permissao);

    /// <summary>Depois de a rota dar o acesso, a permissão deixa de valer, como quando a designação termina.</summary>
    internal void Perder(PermissaoSelecao permissao) => _permissoes.Retirar(permissao);

    internal Task<Result<SessaoDaBancaGravadaDto>> AgendarAsync(DadosDaSessaoNoPedido dados, params ParticipantePedido[]? participantes) =>
        AgendarNaChamadaAsync(Banca.ChamadaId, dados, participantes);

    internal Task<Result<SessaoDaBancaGravadaDto>> AgendarNaChamadaAsync(
        Guid? chamadaId, DadosDaSessaoNoPedido dados, params ParticipantePedido[]? participantes) =>
        AnotarAsync(AgendarSessaoDaBancaCommandHandler.Handle(new(Banca.ProcessoSeletivoId, Acesso, chamadaId, dados, participantes, MotivoDaRemarcacao),
            Preparo(), Travas(), new(SobTrava(), Agenda, Chamadas(), Locais(), new(Unidade)), Autoria(), CancellationToken.None));

    internal Task<Result<SessaoDaBancaGravadaDto>> AlterarAsync(SessaoAgendada sessao, DadosDaSessaoNoPedido dados, PrecondicaoIfMatch? precondicao = null) =>
        AnotarAsync(AlterarSessaoDaBancaCommandHandler.Handle(new(Alvo(sessao, precondicao), dados, MotivoDaRemarcacao), Preparo(), Travas(),
            new(new(SobTrava(), Agenda), Chamadas(), Locais(), Agenda, new(Unidade)), Autoria(), CancellationToken.None));

    internal Task<Result<SessaoDaBancaGravadaDto>> IncluirAsync(SessaoAgendada sessao, params ParticipantePedido[]? participantes) =>
        IncluirComPrecondicaoAsync(sessao, null, participantes);

    internal Task<Result<SessaoDaBancaGravadaDto>> IncluirComPrecondicaoAsync(
        SessaoAgendada sessao, PrecondicaoIfMatch? precondicao, params ParticipantePedido[]? participantes) =>
        AnotarAsync(IncluirParticipantesNaSessaoCommandHandler.Handle(new(Alvo(sessao, precondicao), participantes, MotivoDaRemarcacao), Preparo(),
            Travas(), new(new(SobTrava(), Agenda), Chamadas(), Agenda, new(Unidade)), Autoria(), CancellationToken.None));

    internal PreparoDoMotivoDaRemarcacao Preparo() => new(CifradorDoMotivo);

    /// <summary>As mensagens que as operações do cenário devolveram para sair.</summary>
    internal List<object> Mensagens { get; } = [];

    private async Task<Result<SessaoDaBancaGravadaDto>> AnotarAsync(
        Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> operacao)
    {
        (Result<SessaoDaBancaGravadaDto> resposta, IEnumerable<object> mensagens) = await operacao;
        Mensagens.AddRange(mensagens);
        return resposta;
    }

    internal Task<Result<SessaoDaBancaGravadaDto>> InformarLinksAsync(
        SessaoAgendada sessao, string? entrevista, string? discussao, PrecondicaoIfMatch? precondicao = null) =>
        AnotarAsync(InformarLinksDaSessaoCommandHandler.Handle(new(Alvo(sessao, precondicao), new(entrevista, discussao)), Travas(),
            new(new(SobTrava(), Agenda), new(Agenda, Verificador, Cifrador), Cifrador, Agenda, new(Unidade), IntegracaoDasSalas), Autoria(), CancellationToken.None));

    /// <summary>Uma videoconferência em que a sessão já traz os links informados antes.</summary>
    internal SessaoAgendada NovaSessaoComLinksInformados(string? entrevista, string? discussao)
    {
        SessaoAgendada sessao = NovaSessao(Videoconferencia).Sessao;
        LinksConferidos conferidos = sessao.ConferirLinks(new(entrevista, discussao), new(null, null), Instante, false).Value!;
        sessao.InformarLinks(conferidos, Cifrar(entrevista), Cifrar(discussao), Presidencia, []);
        return sessao;
    }

    internal ConfiguracaoVigenteDoProcesso Configuracoes() => new(Processos, Codecs);

    internal LeituraDasRegrasDaChamada Chamadas(IResolvedorFusoInstitucional? fuso = null) =>
        new(Agenda, Configuracoes(), new InicioDaAnaliseDaConvocacao(ChamadasPublicadas, Processos, Codecs, fuso ?? new ResolvedorFusoDeTeste()), Composicoes);

    internal ComposicaoDaBanca ComposicaoCompleta()
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Banca.BancaId, Presidencia, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, Instante.AddYears(-1), null);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Presidencia, Instante.AddYears(-1));
        return new(Banca.BancaId, [designacao], []);
    }

    /// <summary>A unidade passa a ter no cadastro da banca o local informado; nulo, o cadastro fica sem local.</summary>
    internal void CadastrarOLocal(string? local)
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.Criar(Banca.BancaId, ChaveLocal.Criar("banca").Value!, LugarDaBanca.Etapa);
        ((IParteDoProcesso)banca).VincularProcesso(Banca.ProcessoSeletivoId);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(banca);
        cadastro.Alterar(new("Banca de teste", local, []), Presidencia, Instante).IsSuccess.Should().BeTrue();
        Cadastros.ListarParaLeituraAsync(Banca.ProcessoSeletivoId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == Banca.BancaId), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, CadastroNaRevisao> { [Banca.BancaId] = new(cadastro, new(1)) });
    }

    /// <summary>A unidade encerra a banca.</summary>
    internal void EncerrarABanca() => Cadastros
        .ListarEncerradasAsync(Banca.ProcessoSeletivoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
        .Returns(new HashSet<Guid> { Banca.BancaId });

    /// <summary>Uma convocação da chamada encaminhada à banca, ainda sem sessão.</summary>
    internal ParticipantePedido NovaPessoa()
    {
        AvaliacaoNaAgenda avaliacao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Banca.BancaId, Banca.ChamadaId, null);
        _pessoas.Add(avaliacao);
        return new(avaliacao.ConvocacaoId, null);
    }

    /// <summary>Uma sessão já marcada com uma pessoa, como o banco a guarda, e o pedido que a leva a outra sessão.</summary>
    internal (SessaoAgendada Sessao, ParticipantePedido Pessoa) NovaSessao(DadosDaSessaoNoPedido? dados = null)
    {
        ParticipantePedido pessoa = NovaPessoa();
        AvaliacaoNaAgenda avaliacao = _pessoas[^1];
        (SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes) = Agendada(dados ?? Presencial, pessoa, avaliacao);
        _pessoas[^1] = avaliacao with { ParticipacaoVigente = new(participantes[0].Id, sessao) };
        Presencas.Acompanhar(sessao, participantes);
        sessao.DequeueDomainEvents();
        Agenda.ListarParticipacoesVigentesAsync(sessao.Id, Arg.Any<CancellationToken>()).Returns([participantes[0].Id]);
        Agenda.ObterNaBancaAsync(sessao.Id, Banca.BancaId, Arg.Any<CancellationToken>()).Returns(sessao);
        Agenda.ListarConvocacoesQueJaParticiparamAsync(sessao.Id, Arg.Any<CancellationToken>()).Returns([pessoa.ConvocacaoId]);
        return (sessao, pessoa with { ParticipacaoAnteriorId = participantes[0].Id });
    }

    /// <summary>Uma videoconferência cujos links o banco já guarda.</summary>
    internal SessaoAgendada NovaSessaoComLinks(string? entrevista, string? discussao)
    {
        SessaoAgendada sessao = NovaSessao(Videoconferencia).Sessao;
        Agenda.ObterLinksAsync(sessao.Id, Banca.BancaId, Arg.Any<CancellationToken>()).Returns(new LinksCifradosDaSessao(Cifrar(entrevista), Cifrar(discussao)));
        return sessao;
    }

    /// <summary>O pedido que leva a outra sessão quem está em uma sessão em andamento.</summary>
    internal ParticipantePedido PessoaDeSessaoEmAndamento() =>
        NovaSessao(Presencial with { Inicio = Instante.AddHours(-1), Termino = Instante.AddHours(1) }).Pessoa;

    internal Guid AvaliacaoDe(ParticipantePedido pessoa) => _pessoas.Single(avaliacao => avaliacao.ConvocacaoId == pessoa.ConvocacaoId).AvaliacaoId;

    internal void DefinirVigente(VersaoConfiguracao? versao) =>
        Processos.ObterVersaoVigenteAsync(Banca.ProcessoSeletivoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(versao);

    internal void EntrarEmVigorOutraVersao() => DefinirVigente(DivulgacaoDeTeste.VersaoSemReferenciaTemporal(Banca.ProcessoSeletivoId));

    internal void PassarOTempoAte(DateTimeOffset instante) => Relogio.GetUtcNow().Returns(instante);

    internal void TerminarOEnvioEm(DateTimeOffset fim) => _fimDoEnvio = fim;

    internal void PublicarChamada(Guid chamadaId) => _chamadasPublicadas.Add(chamadaId);

    internal void FalharAoGravar(Exception excecao) =>
        Unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<int>(excecao));

    private static SessaoDaBanca? FormaDeclarada(string? forma) => forma switch
    {
        null => null,
        "PRESENCIAL" => SessaoDaBanca.Criar(forma, LocalDoEdital, null, "banca").Value!,
        _ => SessaoDaBanca.Criar(forma, null, "https://salas.example.org/banca", "banca").Value!,
    };

    internal SessaoAAlterar Alvo(SessaoAgendada sessao, PrecondicaoIfMatch? precondicao = null) =>
        new(Banca.ProcessoSeletivoId, Acesso, sessao.Id, precondicao ?? PrecondicaoIfMatch.DeTags([sessao.ETag]));

    internal TravasDaAgenda Travas() => new(Processos, Composicoes, Agenda, Avaliacoes);

    internal AutoriaDoAto Autoria() => new(_usuario, Relogio);

    internal AcessoAAgendaSobTrava SobTrava() => new(Verificador, Processos, Cadastros);

    private (SessaoAgendada Sessao, IReadOnlyList<ParticipanteDaSessao> Participantes) Agendada(
        DadosDaSessaoNoPedido dados, ParticipantePedido pessoa, AvaliacaoNaAgenda avaliacao)
    {
        SessaoPedida pedida = new(new(dados.Inicio, dados.Termino), dados.Local);
        RegrasDaChamada regras = new(VersaoDaChamada.Id,
            dados.Local is null ? FormaDaSessao.Videoconferencia : FormaDaSessao.Presencial,
            PrimeiroDiaPermitido.DepoisDoEnvio(dados.Inicio!.Value.AddDays(-1), new ResolvedorFusoDeTeste().Resolver().Value!),
            new(ComposicaoCompleta(), null));
        AgendamentoConferido conferido = SessaoAgendada
            .ConferirAgendamento(Banca, pedida, new([pessoa], false), [avaliacao], regras, [], dados.Inicio!.Value.AddDays(-2)).Value!;
        return SessaoAgendada.Agendar(conferido, null, Presidencia);
    }

    // O substituto da cifra põe um byte na frente do link, para o teste distinguir o que está cifrado do que está em claro.
    [return: NotNullIfNotNull(nameof(link))]
    internal static LinkDaSalaCifrado? Cifrar(string? link) => link is null ? null : LinkDaSalaCifrado.Reidratar([1, .. LinkDaSala.Ler(link)!.ParaBytes()]);

    private ChamadaPublicadaView Publicada(Guid chamadaId, DateTimeOffset fimDoEnvio) => new(chamadaId, 1,
        BancaQueAvaliaCadastrosDeTeste.ChaveDaFase, VersaoDaChamada.Id, fimDoEnvio.AddDays(-5), fimDoEnvio.AddDays(-5), fimDoEnvio, Excluida: false);

    private void PrepararLeituras()
    {
        _usuario.Issuer.Returns(Presidencia.Emissor);
        _usuario.UserId.Returns(Presidencia.ContaId);
        Cifrador.DecifrarAsync(Arg.Any<LinkDaSalaCifrado>(), Arg.Any<CancellationToken>())
            .Returns(chamada => LinkDaSala.DeBytes(chamada.Arg<LinkDaSalaCifrado>().ParaBytes()[1..]));
        CifradorDoMotivo.CifrarAsync(Arg.Any<TextoSensivel>(), Arg.Any<CancellationToken>()).Returns(MotivoCifrado);
        PrepararChamadas();
        Cadastros.ListarParaLeituraAsync(default, default!, default).ReturnsForAnyArgs(new Dictionary<Guid, CadastroNaRevisao>());
        Cadastros.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(new HashSet<Guid>());
        Cifrador.CifrarAsync(Arg.Any<LinkDaSala>(), Arg.Any<CancellationToken>())
            .Returns(chamada => Cifrar(chamada.Arg<LinkDaSala>().ParaTexto()));
        PrepararAgenda();
    }

    // A outra chamada, que termina depois, mostra que o prazo lido é o da chamada pedida.
    private void PrepararChamadas()
    {
        Guid outra = Guid.CreateVersion7();
        PublicarChamada(Banca.ChamadaId);
        ChamadasPublicadas.DoProcessoAsync(Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns(_ =>
            [Publicada(outra, _fimDoEnvio.AddDays(30)), .. _chamadasPublicadas.Select(id => Publicada(id, _fimDoEnvio))]);
    }

    private LocalDaSessaoPresencial Locais() => new(Cadastros, Configuracoes());

    private void PrepararAgenda()
    {
        Agenda.ObterChamadaAsync(Banca, Arg.Any<CancellationToken>()).Returns(new ChamadaNaBanca(VersaoDaChamada.Id));
        Agenda.ListarAvaliacoesNaAgendaAsync(Banca, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => [.. Citadas(chamada).Select(Presencas.ComORegistro).Reverse()]);
        Presencas.Responder(Agenda);
        Agenda.ListarAvaliacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Banca.BancaId, Arg.Any<CancellationToken>())
            .Returns(chamada => [.. Citadas(chamada).Select(avaliacao => avaliacao.AvaliacaoId)]);
        Agenda.ListarSessoesDasParticipacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Banca.BancaId, Arg.Any<CancellationToken>())
            .Returns(chamada => [.. _pessoas.Select(avaliacao => avaliacao.ParticipacaoVigente).OfType<ParticipacaoNaAgenda>()
                .Where(vigente => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(vigente.ParticipacaoId)).Select(vigente => vigente.Sessao.Id).Distinct()]);
    }

    private IEnumerable<AvaliacaoNaAgenda> Citadas(NSubstitute.Core.CallInfo chamada) =>
        _pessoas.Where(avaliacao => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(avaliacao.ConvocacaoId));
}
