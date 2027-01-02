namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.IndicacaoDaBanca;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Pagination;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma fase organizada em chamadas que pede o formulário da habilitação, com as etapas e bancas que o teste declarar. Toda análise está
/// em modo manual, toda banca começa pronta e quem pede alcança todas as análises na unidade da fase, até o teste mudar.
/// </summary>
internal sealed class CenarioDaIndicacao
{
    internal static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly CenarioDosDadosAnalisados _dados = new() { ComHabilitacao = true };
    private readonly IPreenchimentoDaConvocacaoRepository _preenchimentos = Substitute.For<IPreenchimentoDaConvocacaoRepository>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly List<ConvocacaoView> _convocadas = [];
    private readonly List<SituacaoDoPreenchimentoDaConvocacao> _envios = [];
    private readonly HashSet<Guid> _semComposicao = [];
    private readonly Dictionary<Guid, string> _corOuRaca = [];
    private readonly Dictionary<Guid, string[]> _deficiencias = [];
    private readonly Dictionary<Guid, string> _nomes = [];
    private readonly List<ChamadaPublicadaView> _chamadas = [];
    private readonly HashSet<Guid> _bancasDeclaradas = [];
    private readonly Dictionary<Guid, Guid> _unidadesDasBancas = [];
    private readonly HashSet<Guid> _foraDoAlcance = [];
    private readonly HashSet<Guid> _encerradas = [];
    private Guid _versaoId;

    internal CenarioDaIndicacao()
    {
        _usuario.Issuer.Returns("emissor");
        _usuario.UserId.Returns("conta-de-quem-indica");
        PrepararChamadas();
        _preenchimentos.ListarSituacoesDasConvocacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao>)
                [.. _envios.Where(envio => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(envio.ConvocacaoId))]);
        ConfigurarAsBancas();
        PrepararAsLeiturasDasInscricoes();
        _dados.Ofertas.Add(OfertasDaIndicacaoDeTeste.Oferta(OfertaId, "Medicina", "Marabá", "LB_PPI", "LI_PCD"));
        ComModo(FormaDeEncaminhamento.Manual);
        Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(chamada => DecisaoDeAcessoDeTeste.Tomada(
            ResultadoDoAcesso.Permitido, chamada.Arg<PermissionRequirement>(), chamada.Arg<ResourceContext>()));
    }

    private void ConfigurarAsBancas()
    {
        Composicoes.ListarParaLeituraAsync(ProcessoId, Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static banca => banca, Composicao));
        Cadastros.ListarEncerradasAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.Arg<IReadOnlyCollection<Guid>>().Where(_encerradas.Contains).ToHashSet());
    }

    internal Guid ProcessoId => _dados.ProcessoId;

    internal Guid FaseId { get; } = Guid.CreateVersion7();

    internal Guid UnidadeId { get; } = Guid.CreateVersion7();

    /// <summary>A oferta em que as pessoas são convocadas quando o teste não diz outra.</summary>
    internal Guid OfertaId { get; } = Guid.CreateVersion7();

    internal EncaminhamentosEmMemoria Encaminhamentos { get; } = new();

    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();

    internal ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();

    internal IFormaDeEncaminhamentoRepository Formas { get; } = Substitute.For<IFormaDeEncaminhamentoRepository>();

    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();

    internal IChamadasPublicadasReader Chamadas { get; } = Substitute.For<IChamadasPublicadasReader>();

    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();

    internal ITrabalhoDasBancasReader Trabalho { get; } = Substitute.For<ITrabalhoDasBancasReader>();

    internal ISessoesDasConvocacoes Sessoes { get; } = Substitute.For<ISessoesDasConvocacoes>();

    internal IVerificadorDeAcesso Verificador { get; } = Substitute.For<IVerificadorDeAcesso>();

    internal IUnitOfWork Unidade { get; } = Substitute.For<IUnitOfWork>();

    internal CenarioDosDadosAnalisados Dados => _dados;

    internal INumerosDasInscricoes Numeros { get; } = Substitute.For<INumerosDasInscricoes>();

    internal IIdentificacaoDasInscricoes Identificacao { get; } = Substitute.For<IIdentificacaoDasInscricoes>();

    internal IPreenchimentoDaConvocacaoRepository Preenchimentos => _preenchimentos;

    /// <summary>A fase com as análises que quem pede alcança, cada uma na sua unidade.</summary>
    internal FaseNaIndicacao Fase => new(ProcessoId, FaseId, BancasDaChamadaDeTeste.ChaveDaFase.Valor, _bancasDeclaradas
        .Except(_foraDoAlcance)
        .ToDictionary(static banca => banca, banca => new UnidadeDaFase(FaseId, _unidadesDasBancas.GetValueOrDefault(banca, UnidadeId))));

    /// <summary>A última chamada publicada, em que as próximas pessoas são convocadas.</summary>
    internal ChamadaPublicadaView ChamadaAtual => _chamadas.Count > 0 ? _chamadas[^1] : PublicarChamada();

    internal ChamadaNaIndicacao Chamada => new(Fase, ChamadaAtual);

    /// <summary>Publica mais uma chamada da fase, que segue a última versão do edital.</summary>
    internal ChamadaPublicadaView PublicarChamada(string? faseChave = null, DateTimeOffset? fimDoEnvio = null)
    {
        ChamadaPublicadaView chamada = new(Guid.CreateVersion7(), _chamadas.Count + 1,
            faseChave ?? BancasDaChamadaDeTeste.ChaveDaFase.Valor, _versaoId, Agora.AddDays(-10), Agora.AddDays(-10), fimDoEnvio ?? Agora.AddDays(5), Excluida: false);
        _chamadas.Add(chamada);
        return chamada;
    }

    /// <summary>A análise da banca passa a ser de uma unidade em que quem pede também tem a permissão.</summary>
    internal void NaUnidade(Guid banca, Guid unidadeId) => _unidadesDasBancas[banca] = unidadeId;

    /// <summary>A análise da banca passa a ser de uma unidade em que quem pede não tem a permissão.</summary>
    internal void ForaDoAlcance(Guid banca) => _foraDoAlcance.Add(banca);

    internal BancaDaEtapa Banca(string chave, TipoDeBanca tipo, params string[] modalidades) =>
        Declarar(BancasDaChamadaDeTeste.Banca(chave, tipo), modalidades);

    internal BancaDaEtapa Declarar(BancaDaEtapa banca, params string[] modalidades)
    {
        _dados.ModalidadesDasBancas[banca.Chave.Valor] = modalidades;
        _bancasDeclaradas.Add(banca.Id);
        return banca;
    }

    internal CenarioDaIndicacao ComEtapas(params EtapaProcesso[] etapas)
    {
        _versaoId = _dados.Publicar(etapas);
        return this;
    }

    internal static EtapaProcesso Etapa(int ordem, params BancaDaEtapa[] bancas) => BancasDaChamadaDeTeste.Etapa(ordem, null, bancas);

    internal static EtapaProcesso EtapaDe(int ordem, PredicadoDnf publico, params BancaDaEtapa[] bancas) =>
        BancasDaChamadaDeTeste.Etapa(ordem, publico, bancas);

    /// <summary>Uma etapa a que só vai quem respondeu ser pardo, numa pergunta obrigatória da inscrição.</summary>
    internal EtapaProcesso EtapaPorCorOuRaca(int ordem, params BancaDaEtapa[] bancas)
    {
        _dados.CorOuRacaObrigatoria = true;
        return EtapaDe(ordem, ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.CorOuRaca, Operador.AlgumDe, new[] { "PARDA" }), bancas);
    }

    /// <summary>A pessoa que enviou o formulário da habilitação e respondeu a cor ou raça na inscrição; nula deixa sem resposta.</summary>
    internal ConvocacaoView QueRespondeu(string modalidade, string? corOuRaca)
    {
        ConvocacaoView convocacao = QueEnviou(modalidade);
        if (corOuRaca is not null) _corOuRaca[convocacao.InscricaoId] = corOuRaca;
        return convocacao;
    }

    /// <summary>Acrescenta uma oferta ao quadro da próxima versão publicada.</summary>
    internal Guid OutraOferta(string curso, string cidade)
    {
        Guid id = Guid.CreateVersion7();
        _dados.Ofertas.Add(OfertasDaIndicacaoDeTeste.Oferta(id, curso, cidade, "LB_PPI", "LI_PCD"));
        return id;
    }

    /// <summary>O curso da oferta padrão muda de nome na próxima versão publicada.</summary>
    internal void RenomearOCurso(string curso)
    {
        _dados.Ofertas.RemoveAll(oferta => oferta.OfertaCursoOrigemId == OfertaId);
        _dados.Ofertas.Add(OfertasDaIndicacaoDeTeste.Oferta(OfertaId, curso, "Marabá", "LB_PPI", "LI_PCD"));
    }

    internal void ComNome(ConvocacaoView convocacao, string nome) => _nomes[convocacao.InscricaoId] = nome;

    internal void ComDeficiencia(ConvocacaoView convocacao, params string[] tipos) => _deficiencias[convocacao.InscricaoId] = tipos;

    internal void CorOuRacaPassaASer(ConvocacaoView convocacao, string corOuRaca) => _corOuRaca[convocacao.InscricaoId] = corOuRaca;

    internal void ComModo(FormaDeEncaminhamento forma) =>
        Formas.ObterEmVigorAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyDictionary<Guid, FormaEmVigor>)chamada.Arg<IReadOnlyCollection<Guid>>()
                .ToDictionary(static analise => analise, _ => new FormaEmVigor(forma, 1)));

    internal void SemModoDefinido() =>
        Formas.ObterEmVigorAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyDictionary<Guid, FormaEmVigor>)chamada.Arg<IReadOnlyCollection<Guid>>()
                .ToDictionary(static analise => analise, static _ => FormaEmVigor.SemDefinicao));

    /// <summary>A banca que a unidade cadastra, sem retificar, ao lado da que o edital declara.</summary>
    internal Guid Cadastrar(BancaDaEtapa origem)
    {
        Guid cadastrada = Guid.CreateVersion7();
        _dados.BancasDaUnidade.Add(new(cadastrada, origem.Id, "Banca cadastrada"));
        return cadastrada;
    }

    internal void Encerrar(Guid banca) => _encerradas.Add(banca);

    internal void SemComposicao(params BancaDaEtapa[] bancas) => _semComposicao.UnionWith(bancas.Select(static banca => banca.Id));

    internal ConvocacaoView Convocada(string modalidade, Guid? inscricaoId = null, Guid? ofertaId = null)
    {
        ChamadaPublicadaView chamada = ChamadaAtual;
        ConvocacaoView convocacao = new(Guid.CreateVersion7(), chamada.ChamadaId, inscricaoId ?? Guid.CreateVersion7(), chamada.Numero,
            ProcessoId, chamada.FaseChave, chamada.VersaoConfiguracaoId, new(Agora.AddDays(-10), Agora.AddDays(5)),
            new(ofertaId ?? OfertaId, modalidade, ModalidadesNoCadastroDeTeste.NomeDe(modalidade)));
        _convocadas.Add(convocacao);
        return convocacao;
    }

    /// <summary>Uma pessoa convocada que enviou o formulário da habilitação nesta convocação.</summary>
    internal ConvocacaoView QueEnviou(string modalidade, Guid? inscricaoId = null, Guid? ofertaId = null)
    {
        ConvocacaoView convocacao = Convocada(modalidade, inscricaoId, ofertaId);
        _envios.Add(new(convocacao.Id, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao).Valor,
            SituacaoDoPreenchimento.Enviado, Agora));
        return convocacao;
    }

    internal static string Numero(Guid inscricaoId) => $"INS-{inscricaoId:N}";

    internal Task<Result<PaginaDeConvocacoesDaAnalise>> ListarAsync(Guid? analiseId, int limite = 20,
        (string SortKey, Guid Id)? depois = null, bool incluirTotal = false, FiltrosPedidosDasConvocacoes? filtros = null) =>
        Consulta().ListarAsync(new(Fase, (filtros ?? new()) with { AnaliseId = analiseId },
            new(depois?.Id, depois?.SortKey, limite, Kernel.Pagination.PaginationDirection.Next), incluirTotal), CancellationToken.None);

    internal Task<Result<ResumoDasConvocacoesDaAnaliseDto>> ResumirAsync(
        Guid? analiseId, FiltrosPedidosDasConvocacoes? filtros = null) =>
        Consulta().ResumirAsync(new(Fase, (filtros ?? new()) with { AnaliseId = analiseId }), CancellationToken.None);

    internal ApuracaoDasConvocacoesDaAnalise Apuracao() => new(Convocados(), Cabem());

    internal DadosDasPessoasNaAnalise DadosDasPessoas() => new(Numeros, Identificacao, _dados.Respostas);

    private ConsultaDasConvocacoesDaAnalise Consulta() => new(new(Chamadas, Analises()), Apuracao(), DadosDasPessoas(),
        new PaginadorEmMemoria(), new(Verificador), Verificador, Motivos());

    private MotivosDasEntrevistas Motivos()
    {
        LeituraDaEsperaPorEntrevista espera = new(Convocacoes, _dados.Configuracoes, Convocados(), Encaminhamentos);
        LeituraDaMarcacaoDasEntrevistas leitura = new(espera, Trabalho, new(Composicoes, Cadastros), Agenda, Encaminhamentos);
        InicioDaAnaliseDaConvocacao inicio = new(Chamadas, _dados.Processos, _dados.Codecs, _dados.Fuso);
        LeituraDasRegrasDaChamada regras = new(Agenda, _dados.Configuracoes, inicio, Composicoes);
        return new(leitura, regras, Sessoes, Composicoes, new FakeTimeProvider(Agora));
    }

    internal Task<Result<BancaIndicadaDto>> IndicarAsync(Guid? analiseId, Guid? bancaId, params Guid[] convocacaoIds)
    {
        FakeTimeProvider relogio = new(Agora);
        IndicacaoDaBancaPelaUnidade indicacao = new(Analises(), Cabem(), new(Convocados(), new(Composicoes, Cadastros)), Composicoes,
            new(Encaminhamentos), new AutoriaDoAto(_usuario, relogio), Unidade);
        return indicacao.IndicarAsync(new IndicarBancaCommand(Chamada, analiseId, bancaId, convocacaoIds), CancellationToken.None);
    }

    private LeituraDasAnalisesDaChamada Analises() => new(_dados.Configuracoes);

    private void PrepararChamadas()
    {
        Chamadas.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _chamadas.ToList());
        Convocacoes.DaChamadaAsync(default, default).ReturnsForAnyArgs(chamada =>
            _convocadas.Where(convocacao => convocacao.ChamadaId == chamada.Arg<Guid>()).ToList());
        Convocacoes.DasChamadasAsync(default!, default).ReturnsForAnyArgs(chamada =>
            _convocadas.Where(convocacao => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(convocacao.ChamadaId)).ToList());
    }

    private void PrepararAsLeiturasDasInscricoes()
    {
        Numeros.LerAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyDictionary<Guid, string>)chamada.Arg<IReadOnlyCollection<Guid>>()
                .ToDictionary(static id => id, Numero));
        Identificacao.LerNomesAsync(ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyDictionary<Guid, string>)chamada.Arg<IReadOnlyCollection<Guid>>()
                .Where(_nomes.ContainsKey).ToDictionary(static id => id, id => _nomes[id]));
        _dados.Inscricoes.ObterResumosAsync(ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<ResumoDaInscricaoDoProcesso>)[.. chamada.Arg<IReadOnlyList<Guid>>().Select(Resumo)]);
        _dados.Respostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)
                [.. chamada.Arg<IReadOnlyCollection<Guid>>().Select(id => Lida(id, chamada.Arg<RespostasPedidas>()))]);
    }

    private AnalisesQueCabemAUnidade Cabem() => new(Formas);

    private LeituraDosConvocadosNaIndicacao Convocados() => new(Convocacoes, _preenchimentos, Encaminhamentos,
        new(_dados.Inscricoes, _dados.Resolucao()));

    private RespostasLidas Lida(Guid inscricaoId, RespostasPedidas pedidas)
    {
        Dictionary<string, string> respondidas = [];
        Responder(respondidas, pedidas, CenarioDosDadosAnalisados.CorOuRaca, _corOuRaca.GetValueOrDefault(inscricaoId));
        Dictionary<string, string[]>? comVariosValores = _deficiencias.TryGetValue(inscricaoId, out string[]? tipos)
            ? new() { [CenarioDosDadosAnalisados.Deficiencia] = tipos }
            : null;
        return _dados.Lida(pedidas, respondidas, comVariosValores) with { InscricaoId = inscricaoId };
    }

    private static void Responder(Dictionary<string, string> respondidas, RespostasPedidas pedidas, string dado, string? resposta)
    {
        if (resposta is not null && pedidas.Dados.Contains(dado)) respondidas[dado] = resposta;
    }

    private ResumoDaInscricaoDoProcesso Resumo(Guid id) =>
        new(id, Numero(id), SituacaoInscricao.Enviada, _versaoId, null, null, null, null, Agora.AddDays(-20));

    private ComposicaoDaBanca Composicao(Guid bancaId) => new(bancaId, _semComposicao.Contains(bancaId)
        ? [] : TitularesDeTeste.Tres(bancaId, Agora), []);
}
