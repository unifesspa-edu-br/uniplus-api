namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ListaDeConferenciaDaAnalise;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.FormasDeEncaminhamento;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo publicado com duas bancas documentais da mesma análise e a da importação das notas do INEP na fase, e uma banca de
/// heteroidentificação com sessão na etapa; e os comandos do cadastro sobre ele.
/// </summary>
internal sealed class CenarioDoCadastroDasBancas
{
    private static readonly string[] Modalidades = ["LI_PPI"];

    private readonly ConfiguracaoComBancasDeTeste _bancas;

    /// <param name="organizadaEmChamadas">Se a fase é organizada em chamadas.</param>
    /// <param name="unidadeDaEtapa">A unidade que cuida das bancas da etapa; nula deixa a da fase.</param>
    /// <param name="periodoDaFase">O período da fase no cronograma; nulo quando ela não o declara.</param>
    /// <param name="bancasAMais">As bancas que o teste acrescenta às do cenário.</param>
    internal CenarioDoCadastroDasBancas(bool organizadaEmChamadas = true, UnidadeResponsavelSnapshot? unidadeDaEtapa = null,
        (DateTimeOffset Inicio, DateTimeOffset Fim)? periodoDaFase = null, Action<ConfiguracaoComBancasDeTeste>? bancasAMais = null)
    {
        _bancas = BancasFixas(organizadaEmChamadas).ComPeriodoDaFase(periodoDaFase?.Inicio, periodoDaFase?.Fim);
        if (unidadeDaEtapa is not null) _bancas.ComUnidadeDasBancas("hetero", unidadeDaEtapa);
        bancasAMais?.Invoke(_bancas);
        Processo = new(_bancas);
        Processo.Composicoes.TravarParaEncaminharAsync(default, default!, default)
            .ReturnsForAnyArgs(chamada => TravarAsync(chamada.Arg<IReadOnlyCollection<Guid>>()));
        Atuacoes = new(Processo.Roteiro);
        Acesso = new(Processo.Acesso, Processo.Fases, Processo.Processos, Processo.Analises);
        SobTrava = new(new BloqueioDasBancasParalelas(Leitura(), Processo.Composicoes), Processo.Composicoes, Processo.Cadastros);
    }

    private static ConfiguracaoComBancasDeTeste BancasFixas(bool organizadaEmChamadas) =>
        new ConfiguracaoComBancasDeTeste(organizadaEmChamadas)
            .ComBancaNaFase("documental", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComBancaNaFase("documental_2", TipoDeBanca.AnaliseDocumental, Modalidades)
            .ComBancaNaFase("inep", TipoDeBanca.ImportacaoDasNotasDoInep, null)
            .ComEtapa(1, TipoDeBanca.Heteroidentificacao, Modalidades, ["hetero"])
            .ComSessao("hetero");

    internal static DadosDoCadastroDaBanca Validos => new("Banca A", "Bloco 1", [Periodo(1)]);

    /// <summary>Nome, local e período recusados, nesta ordem.</summary>
    internal static DadosDoCadastroDaBanca Invalidos => new(null, new('l', 301), [Periodo(null)]);

    internal static IReadOnlyList<string> RecusasDosInvalidos { get; } =
    [
        "nome: CadastroDaBanca.NomeObrigatorio", "local: CadastroDaBanca.LocalAcimaDoLimite",
        "periodosDeTrabalho[0]: CadastroDaBanca.PeriodoDeTrabalhoInvalido",
    ];

    internal CenarioDaFormaDeEncaminhamento Processo { get; }

    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();

    internal IJulgamentosDeRecurso Julgamentos { get; } = Substitute.For<IJulgamentosDeRecurso>();

    internal IReexamesDosRecursos Reexames { get; } = Substitute.For<IReexamesDosRecursos>();

    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();

    internal AtuacoesNasBancasEmMemoria Atuacoes { get; }

    /// <summary>As listas ativas do cadastro da Configuração.</summary>
    internal IListaDeConferenciaReader Listas { get; } = Substitute.For<IListaDeConferenciaReader>();

    /// <summary>As bancas do último bloqueio.</summary>
    internal IReadOnlyCollection<Guid> Travadas { get; private set; } = [];

    /// <summary>O que outra pessoa faz, uma vez, enquanto a próxima operação espera o bloqueio.</summary>
    internal Func<Task>? DuranteAEspera { get; set; }

    internal Guid Documental => _bancas.DaFase("documental");

    internal Guid SegundaDocumental => _bancas.DaFase("documental_2");

    internal Guid ImportacaoDoInep => _bancas.DaFase("inep");

    internal Guid Hetero => _bancas.DaEtapa("hetero");

    internal Guid Etapa => _bancas.EtapaDa("hetero");

    internal Guid DaFase(string chave) => _bancas.DaFase(chave);

    internal Guid DaEtapa(string chave) => _bancas.DaEtapa(chave);

    internal Guid EtapaDa(string chave) => _bancas.EtapaDa(chave);

    private AcessoAoCadastroDasBancas Acesso { get; }

    private CadastroDaBancaSobTrava SobTrava { get; }

    internal static PeriodoDeTrabalhoInformado Periodo(int? chamada) =>
        new(chamada, CenarioDaFormaDeEncaminhamento.Agora.AddDays(30), CenarioDaFormaDeEncaminhamento.Agora.AddDays(30).AddHours(4));

    internal static PrecondicaoIfMatch Lida(string etag) => PrecondicaoIfMatch.DeTags([etag]);

    internal Task<Result<BancaCadastradaDto>> Cadastrar(
        Guid declarada, DadosDoCadastroDaBanca dados, Guid? copiarDe = null, Guid? etapa = null) =>
        new CadastrarBancaCommandHandler(Acesso, Processo.Composicoes, Processo.Cadastros, new ResolvedorFusoDeTeste(),
                CenarioDaFormaDeEncaminhamento.Autoria(), Processo.Unidade())
            .Handle(new(new(Processo.ProcessoId, Processo.FaseId, etapa, declarada), dados, copiarDe), CancellationToken.None);

    /// <summary>Cadastra ao lado da primeira banca documental uma banca válida e devolve o identificador dela.</summary>
    internal async Task<Guid> CadastradaAsync()
    {
        Result<BancaCadastradaDto> resultado = await Cadastrar(Documental, Validos);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!.BancaId;
    }

    internal Task<Result<RevisaoDoRegistro>> Alterar(Guid banca, DadosDoCadastroDaBanca dados, PrecondicaoIfMatch lida, Guid? etapa = null) =>
        new AlterarCadastroDaBancaCommandHandler(Acesso, SobTrava, Processo.Cadastros, Leitura(),
                new ResolvedorFusoDeTeste(), CenarioDaFormaDeEncaminhamento.Autoria(), Processo.Unidade())
            .Handle(new(NoLugar(banca, etapa), dados, lida), CancellationToken.None);

    internal Task<Result<RevisaoDoRegistro>> DefinirParametros(
        Guid declarada, int? duracao, PrecondicaoIfMatch lida, Guid? etapa = null,
        int? daPessoaCandidata = null, int? daBanca = null, int? antecedencia = null) =>
        DefinirParametros(new(new(Processo.ProcessoId, Processo.FaseId, etapa, declarada), duracao, daPessoaCandidata, daBanca, antecedencia, null, lida));

    internal List<object> MensagensDosParametros { get; } = [];

    internal async Task<Result<RevisaoDoRegistro>> DefinirParametros(DefinirParametrosDaEntrevistaCommand comando)
    {
        (Result<RevisaoDoRegistro> resultado, IEnumerable<object> mensagens) = await new DefinirParametrosDaEntrevistaCommandHandler(
                Acesso, Processo.Composicoes, Processo.ParametrosDasEntrevistas, CenarioDaFormaDeEncaminhamento.Autoria(), Processo.Unidade(), Agenda)
            .Handle(comando, CancellationToken.None);
        MensagensDosParametros.AddRange(mensagens);
        return resultado;
    }

    /// <summary>A lista ativa do cadastro com os itens dados; chamada de novo com o mesmo identificador, muda os itens dela.</summary>
    internal Guid ListaNoCadastro(string nome, Guid? id = null, params ItemDaListaDeConferenciaView[] itens)
    {
        Guid lista = id ?? Guid.CreateVersion7();
        Listas.ObterAtivaPorIdAsync(lista, Arg.Any<CancellationToken>())
            .Returns(new ListaDeConferenciaView(lista, nome.ToUpperInvariant(), nome, itens));
        return lista;
    }

    internal Task<Result<RevisaoDoRegistro>> EscolherLista(Guid declarada, Guid? listaId, PrecondicaoIfMatch lida, Guid? etapa = null) =>
        new EscolherListaDeConferenciaCommandHandler(Acesso, Processo.Composicoes, Processo.EscolhasDeLista, Listas,
                CenarioDaFormaDeEncaminhamento.Autoria(), Processo.Unidade())
            .Handle(new(new(Processo.ProcessoId, Processo.FaseId, etapa, declarada), listaId, lida), CancellationToken.None);

    internal Task<Result> Encerrar(Guid banca, Guid? etapa = null) =>
        new EncerrarBancaCommandHandler(
                Acesso, SobTrava, new ConferenciaDasPendenciasDaBanca(Avaliacoes, Julgamentos, Reexames, Agenda, CenarioDaFormaDeEncaminhamento.Autoria()), CenarioDaFormaDeEncaminhamento.Autoria(), Processo.Unidade())
            .Handle(new(NoLugar(banca, etapa)), CancellationToken.None);

    /// <summary>A revisão do cadastro que a unidade leria agora.</summary>
    internal RevisaoDoRegistro RevisaoDa(Guid banca) =>
        Processo.Cadastros.Gravados.SingleOrDefault(cadastro => cadastro.Id == banca) is { } cadastro
            ? Processo.Cadastros.ObterRevisao(cadastro) : RevisaoDoRegistro.SemRegistro;

    internal void DeixarSemResultado(Guid banca, int pessoas) =>
        Avaliacoes.ContarSemResultadoNaBancaAsync(banca, Arg.Any<CancellationToken>()).Returns(pessoas);

    internal void DeixarSemDecisao(Guid banca, int julgamentos) =>
        Julgamentos.ContarSemDecisaoNaBancaAsync(Processo.ProcessoId, banca, Arg.Any<CancellationToken>()).Returns(julgamentos);

    internal void DeixarSemReexame(Guid banca, int recursos) =>
        Reexames.ContarSemConclusaoNaBancaAsync(banca, Arg.Any<CancellationToken>()).Returns(recursos);

    internal void MarcarSessoes(Guid banca, int sessoes) =>
        Agenda.ContarSessoesMarcadasAsync(banca, CenarioDaFormaDeEncaminhamento.Agora, Arg.Any<CancellationToken>()).Returns(sessoes);

    /// <summary>As recusas da operação feita sem a permissão de designar, que volta a valer depois dela.</summary>
    internal async Task<string[]> SemPermissaoAsync(Func<Task<string[]>> operacao)
    {
        Processo.Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Negado);
        string[] recusas = await operacao();
        Processo.Responder(PermissaoSelecao.BancasDesignar, ResultadoDoAcesso.Permitido);
        return recusas;
    }

    internal static async Task<string[]> RecusasAsync<T>(Task<Result<T>> operacao) => Recusas((await operacao).Errors);

    internal static async Task<string[]> RecusasAsync(Task<Result> operacao) => Recusas((await operacao).Errors);

    private static string[] Recusas(IEnumerable<FieldError> erros) =>
        [.. erros.Select(static erro => erro.Field is null ? erro.Error.Code : $"{erro.Field}: {erro.Error.Code}")];

    private LeituraDaDesignacao Leitura() =>
        new(Processo.Processos, Processo.Codecs, Substitute.For<IInscricaoDoSujeitoNoProcesso>(), Atuacoes, Processo.Cadastros);

    private async Task TravarAsync(IReadOnlyCollection<Guid> bancas)
    {
        if (DuranteAEspera is { } outraOperacao)
        {
            DuranteAEspera = null;
            await outraOperacao();
        }

        Travadas = bancas;
        Processo.Roteiro.Add(bancas.Count > 1 ? "trava as bancas paralelas" : bancas.Single() == Documental ? "trava a primeira banca" : "trava a banca");
    }

    private BancaNoLugar NoLugar(Guid banca, Guid? etapa) => new(Processo.ProcessoId, Processo.FaseId, etapa, banca);
}
