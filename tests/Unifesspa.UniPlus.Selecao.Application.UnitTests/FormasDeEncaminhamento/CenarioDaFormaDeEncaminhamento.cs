namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.ListaDeConferenciaDaAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Um processo publicado com as bancas dadas, uma pessoa com todas as permissões em qualquer unidade e as definições em memória.</summary>
internal sealed class CenarioDaFormaDeEncaminhamento
{
    internal static readonly DateTimeOffset Agora = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private readonly Dictionary<(string Permissao, Guid? Unidade), ResultadoDoAcesso> _respostas = [];
    private readonly List<(Guid? EtapaId, ComposicaoDaBanca Composicao)> _completas = [];

    internal CenarioDaFormaDeEncaminhamento(ConfiguracaoComBancasDeTeste bancas, Guid? processoId = null)
    {
        ProcessoId = processoId ?? Guid.CreateVersion7();
        ConfiguracaoPublicada configuracao = bancas.Configuracao();
        FaseId = PrimeiraFase(configuracao).Id;
        Formas = new(Roteiro);
        Cadastros = new(Roteiro, IdentidadesDasBancasDeTeste.Declaradas(configuracao, ProcessoId));
        ParametrosDasEntrevistas = new(Roteiro);
        EscolhasDeLista = new(Roteiro);
        PrepararVersao(configuracao);
        PrepararAcesso(configuracao);
        PrepararAsBancas();
        Analises = new(new ConfiguracaoVigenteDoProcesso(Processos, Codecs), new RelogioFixo(Agora));
    }

    private void PrepararAsBancas()
    {
        Composicoes.ListarParaLeituraAsync(
                ProcessoId, FaseId, Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => _completas
                .Where(item => item.EtapaId == chamada.ArgAt<Guid?>(2) && chamada.Arg<IReadOnlyCollection<Guid>>().Contains(item.Composicao.BancaId))
                .ToDictionary(static item => item.Composicao.BancaId, static item => item.Composicao));
        Designacoes.ListarEmExercicioAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Agora, Arg.Any<CancellationToken>())
            .Returns(chamada => [.. _completas.Where(item => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(item.Composicao.BancaId))
                .SelectMany(static item => item.Composicao.Designacoes)]);
    }

    internal Guid ProcessoId { get; }

    internal Guid FaseId { get; }

    /// <summary>As operações no banco que o teste acompanha, na ordem em que aconteceram.</summary>
    internal List<string> Roteiro { get; } = [];

    internal IVerificadorDeAcesso Acesso { get; } = Substitute.For<IVerificadorDeAcesso>();

    /// <summary>Os desfechos registrados: a unidade e o resultado de cada decisão, um grupo por chamada.</summary>
    internal List<(Guid? Unidade, ResultadoDoAcesso Resultado)[]> Registros { get; } = [];

    internal IUnidadeDasBancasNaVersaoVigente Fases { get; } = Substitute.For<IUnidadeDasBancasNaVersaoVigente>();

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal IRegistroCodecsEnvelope Codecs { get; private set; } = null!;

    internal FormasDeEncaminhamentoEmMemoria Formas { get; }

    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();

    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();

    internal CadastrosDasBancasEmMemoria Cadastros { get; }

    internal ParametrosDaEntrevistaEmMemoria ParametrosDasEntrevistas { get; }

    internal EscolhasDeListaEmMemoria EscolhasDeLista { get; }

    internal AnalisesNaVersaoVigente Analises { get; }

    internal Task<Result<AnalisesComBancasDto>> Listar(Guid? faseId = null) =>
        new ListarAnalisesComBancasQueryHandler(
                new(Analises), Acesso, Formas, new(Composicoes, Designacoes, Cadastros), new(Cadastros, ParametrosDasEntrevistas, EscolhasDeLista),
                new RelogioFixo(Agora))
            .Handle(new(ProcessoId, faseId ?? FaseId), CancellationToken.None);

    internal Task<Result<AnalisesComBancasDoProcessoDto>> ListarDoProcesso() =>
        new ListarAnalisesComBancasDoProcessoQueryHandler(new(Analises), Acesso).Handle(new(ProcessoId), CancellationToken.None);

    internal Task<Result<FormaDeEncaminhamentoLidaDto>> Obter(Guid banca, Guid? etapaId = null, Guid? faseId = null) =>
        new ObterFormaDeEncaminhamentoQueryHandler(Acesso, Fases, Analises, Formas)
            .Handle(new(new(ProcessoId, faseId ?? FaseId, etapaId, banca)), CancellationToken.None);

    internal Task<Result<FormaDeEncaminhamentoLidaDto>> Definir(
        Guid banca, FormaDeEncaminhamento? forma, PrecondicaoIfMatch lida, Guid? etapaId = null) =>
        new DefinirFormaDeEncaminhamentoCommandHandler(Acesso, Fases, Processos, Analises, Formas, Autoria(), Unidade())
            .Handle(new(new(ProcessoId, FaseId, etapaId, banca), forma, lida), CancellationToken.None);

    internal bool ConsultouAcesso() => Acesso.ReceivedCalls().Any(static chamada => chamada.GetMethodInfo().Name == nameof(IVerificadorDeAcesso.ExigirAsync));

    /// <summary>O que o acesso responde à permissão na unidade dada ou, sem unidade, em todas as que não têm resposta própria.</summary>
    internal void Responder(PermissaoSelecao permissao, ResultadoDoAcesso resultado, UnidadeResponsavelSnapshot? naUnidade = null) =>
        _respostas[(permissao.Codigo, naUnidade?.OrigemId)] = resultado;

    /// <summary>A pessoa passa a ter as permissões dadas só na unidade dada.</summary>
    internal void SoNaUnidade(UnidadeResponsavelSnapshot unidade, params PermissaoSelecao[] permissoes)
    {
        _respostas.Clear();
        foreach (PermissaoSelecao permissao in permissoes)
        {
            Responder(permissao, ResultadoDoAcesso.Permitido, unidade);
        }
    }

    /// <summary>Designa à banca os três titulares que o edital de teste exige, com a presidência.</summary>
    internal void Completar(Guid banca, Guid? etapaId = null)
    {
        DesignacaoNaBanca[] titulares =
        [
            TitularesDeTeste.Titular(banca, "b", Agora), TitularesDeTeste.Titular(banca, "a", Agora),
            TitularesDeTeste.Titular(banca, "c", Agora, FuncaoNaBanca.Presidencia),
        ];
        _completas.Add((etapaId, new(banca, titulares, [])));
    }

    /// <summary>Registra as definições dadas, uma por dia, na ordem.</summary>
    internal void Definir(Guid banca, params FormaDeEncaminhamento[] formas)
    {
        FormaEmVigor emVigor = FormaEmVigor.SemDefinicao;
        foreach (FormaDeEncaminhamento forma in formas)
        {
            DefinicaoDaFormaDeEncaminhamento definicao = DefinicaoDaFormaDeEncaminhamento.Registrar(
                ProcessoId, banca, emVigor, forma, new PessoaDaBanca("emissor", "conta", "Rebeca de Teste"), Agora.AddDays(emVigor.Revisao - 10));
            Formas.Definicoes.Add(definicao);
            emVigor = definicao.ComoFormaEmVigor();
        }
    }

    internal static AutoriaDoAto Autoria()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Issuer.Returns("emissor");
        usuario.UserId.Returns("conta");
        usuario.NomeCompleto.Returns("Rebeca de Teste");
        return new(usuario, new RelogioFixo(Agora));
    }

    internal IUnitOfWork Unidade()
    {
        IUnitOfWork unidade = Substitute.For<IUnitOfWork>();
        unidade.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns(1).AndDoes(_ => Roteiro.Add("salva"));
        return unidade;
    }

    private static FaseCronograma PrimeiraFase(ConfiguracaoPublicada configuracao) =>
        OrdemDaConfiguracao.Fases(configuracao.Cronograma.CronogramaFases).First();

    private void PrepararVersao(ConfiguracaoPublicada configuracao)
    {
        EnvelopeReidratado modelo = ApoioDoFormularioApresentado.EnvelopeCom();
        Codecs = ApoioDoFormularioApresentado.RegistroReidratando(new(
            configuracao, modelo.Dados, modelo.HashDocumento, modelo.FusoHorario, modelo.Retificacao, modelo.Conformidade, modelo.DadosDeCatalogo));
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(
            ProcessoId, new DocumentoCongelado("{}"u8.ToArray(), ApoioDoFormularioApresentado.VersaoCorrenteReconhecida, "canonical-json/sha256@v1", new string('a', 64)),
            Guid.CreateVersion7(), "conta", Agora.AddDays(-30));
        Processos.ListarBancasNoCadastroDaUnidadeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => Cadastros.NoCadastroDaUnidade());
        Processos.TravarParaLeituraAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(Task.CompletedTask).AndDoes(_ => Roteiro.Add("trava o processo"));
        Processos.ObterVersaoVigenteAsync(ProcessoId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(versao).AndDoes(_ => Roteiro.Add("lê a versão vigente"));
        Processos.ObterVersaoAtualAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(versao).AndDoes(_ => Roteiro.Add("lê a última versão"));
    }

    private void PrepararAcesso(ConfiguracaoPublicada configuracao)
    {
        Guid? daFase = PrimeiraFase(configuracao).UnidadeResponsavel!.OrigemId;
        Fases.DaFaseAsync(ProcessoId, FaseId, Arg.Any<CancellationToken>()).Returns(UnidadeQueCuidaDasBancas.Da(FaseId, daFase, null));
        foreach (EtapaProcesso etapa in configuracao.Avaliacao.Etapas)
        {
            Fases.DaEtapaAsync(ProcessoId, etapa.Id, Arg.Any<CancellationToken>())
                .Returns(UnidadeQueCuidaDasBancas.Da(FaseId, daFase, etapa.UnidadeDasBancas?.OrigemId));
        }

        Responder(PermissaoSelecao.BancasConsultar, ResultadoDoAcesso.Permitido);
        Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Permitido);
        PrepararVerificador();
    }

    private void PrepararVerificador()
    {
        Acesso.ExigirAsync(default!, default, default).ReturnsForAnyArgs(chamada => Resposta(chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext>()));
        Acesso.PodeAsync(default!, default, default).ReturnsForAnyArgs(chamada => Resposta(chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext>()));
        Acesso.AvaliarAsync(default!, default, default).ReturnsForAnyArgs(chamada => DecisaoDeAcessoDeTeste.Tomada(
            Resposta(chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext>()), chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext>()));
        Acesso.RegistrarDesfechoAsync(default!, default, default).ReturnsForAnyArgs(Task.CompletedTask).AndDoes(chamada =>
            Registros.Add([.. chamada.Arg<IReadOnlyCollection<DecisaoDeAcesso>>().Select(static decisao => (UnidadeDe(decisao), decisao.Resultado))]));
    }

    private static Guid? UnidadeDe(DecisaoDeAcesso decisao) => decisao switch
    {
        DecisaoPermitida permitida => permitida.Resource.UnidadeProprietariaId,
        DecisaoNegada negada => negada.Resource.UnidadeProprietariaId,
        _ => null,
    };

    private ResultadoDoAcesso Resposta(PermissionRequirement requisito, ResourceContext resource) =>
        _respostas.TryGetValue((requisito.Permissao, resource.UnidadeProprietariaId), out ResultadoDoAcesso naUnidade)
            ? naUnidade : _respostas.GetValueOrDefault((requisito.Permissao, null), ResultadoDoAcesso.Negado);
}
