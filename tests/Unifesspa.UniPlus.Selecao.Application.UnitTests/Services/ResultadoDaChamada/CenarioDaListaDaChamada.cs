namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDoResultadoDaChamada;

/// <summary>Uma chamada com uma pessoa que não enviou e outra avaliada em três bancas, com assinante apto e motivo definido.</summary>
internal sealed class CenarioDaListaDaChamada
{
    internal const string Conta = "conta-de-quem-publica";
    internal const string NomeDaPessoa = "Pessoa de teste";
    internal const string NumeroSemEnvio = "123";
    internal const string NumeroAvaliada = "456";
    internal const string DescricaoMotivoSemEnvio = "Não enviou os documentos";

    private const string DescricaoMotivoDaAvaliacao = "Documento não aceito";

    internal static readonly BancaRequerida Documental = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental);
    internal static readonly BancaRequerida Entrevista = BancasDeTeste.DaFase(TipoDeBanca.Entrevista);
    internal static readonly BancaRequerida Correcao = BancasDeTeste.DaFase(TipoDeBanca.CorrecaoDeRedacoes);

    private readonly ConvocacaoView _semEnvio;
    private readonly ConvocacaoView _avaliada;
    private readonly Guid _motivoDaAvaliacao;

    internal CenarioDaListaDaChamada()
    {
        Versao = Publicar();
        _motivoDaAvaliacao = ConfigurarMotivos();
        _semEnvio = Convocar(envia: false);
        _avaliada = Convocar(envia: true);
        ConcluirAvaliada();
        Leitura = CriarLeitura();
        Situacao = new(Pessoas.Chamadas.Vigentes, Leitura, new ConferenciaDosAssinantesDoResultado(Cadastro));
        Origem = new OrigemDaListaDaChamada(Pessoas.Chamadas.Processos, Leitura, Situacao, Pessoas.Chamadas.Ciclos,
            new RelogioFixo(Pessoas.Chamadas.Agora));
        PermitirAcesso();
    }

    internal CenarioDasPessoasDoResultado Pessoas { get; } = new();

    internal FaseCronograma Fase { get; } = FaseComBancasEAssinantes([Conta], Documental, Entrevista, Correcao);

    internal Guid CursoId { get; } = Guid.CreateVersion7();

    internal AssinantesDaEmissao Assinantes { get; } = AssinantesDaEmissao.Criar([new AssinanteApto(1, Conta, NomeDaPessoa)]);

    internal VersaoConfiguracao Versao { get; }

    internal ChamadaPublicadaView Chamada { get; private set; } = null!;

    internal LeituraDaListaDaChamada Leitura { get; }

    internal ConferenciaDaSituacaoDaLista Situacao { get; }

    internal IOrigemDoDocumento Origem { get; }

    private LeituraDosAssinantesDaConfiguracao Cadastro { get; } = CadastroDeTeste();

    internal Guid ProcessoId => Pessoas.Chamadas.ProcessoId;

    internal Guid ProdutoId => Fase.Produtos.Single().Id;

    internal string Chave => IdentidadeDoItemDoEdital.DaFase(Fase, Fase.Produtos.Single()).Chave;

    internal OcorrenciaDoItemDoEdital Item => OcorrenciaDoItemDoEdital.Criar(ProcessoId, Chave, 1);

    internal Task<Result<PedidoConferido>> ConferirAsync()
    {
        ItemDaChamada item = new(Pessoas.Chamadas.Chamadas, Pessoas.Chamadas.Processos, Pessoas.Chamadas.Codecs,
            new RelogioFixo(Pessoas.Chamadas.Agora));
        AcessoAPublicacaoDaChamada acesso = new(item, FasesVigentes(), Pessoas.Chamadas.Verificador);
        IConferenciaDoPedido<PedirListaDaChamadaCommand> conferencia = new ConferenciaDoPedidoDaLista(
            acesso, Pessoas.Chamadas.Localizacao(), Pessoas.Chamadas.Ciclos, Leitura, Situacao);
        PedirListaDaChamadaCommand pedido = new(ProcessoId, Fase.Id, Chamada.ChamadaId, ProdutoId);
        return conferencia.ConferirAsync(pedido, Pessoas.Chamadas.Agora, CancellationToken.None);
    }

    internal async Task<DocumentoDoResultado> DocumentoAsync()
    {
        Result<DadosDaOrigem> dados = await MontarDadosAsync();
        string resumo = ResumoDoDocumento.ComAssinantes(dados.Value!.ResumoSemAssinantes, Assinantes.Aptos);
        return DocumentoDoResultado.Pedir(Item, new ChamadaDeOrigem(Chamada.ChamadaId), Versao.Id, resumo,
            new(Conta, NomeDaPessoa, Pessoas.Chamadas.Agora), Pessoas.Chamadas.Agora.AddHours(1), Assinantes);
    }

    internal Task<Result<DadosDaOrigem>> LerAsync(DocumentoDoResultado documento) =>
        Leitura.LerAsync(documento, Pessoas.Chamadas.Agora, CancellationToken.None);

    internal TabelaDoDocumento Tabela(DadosDaOrigem dados) => dados.Montar(new Dictionary<Guid, string>(), Assinantes)
        .OfType<ArquivoPdfAConverter>().Single().MontarTabelas().Secoes.Single().Tabelas.Single();

    internal void AlterarResultadoDaAvaliada() =>
        Pessoas.AlterarDecisao(_avaliada, Documental.Id, deferida: false, motivoId: _motivoDaAvaliacao);

    private async Task<Result<DadosDaOrigem>> MontarDadosAsync()
    {
        Result<ChamadaLocalizada> localizada = await Leitura.LocalizarAsync(
            ProcessoId, Chamada.ChamadaId, Chave, Pessoas.Chamadas.Agora, CancellationToken.None);
        return await Leitura.MontarDadosAsync(localizada.Value!, Pessoas.Chamadas.Agora, Guid.Empty, CancellationToken.None);
    }

    private VersaoConfiguracao Publicar()
    {
        ConfiguracaoDaVersaoDeTeste declarada = new(Fase) { Formularios = [FormularioComFim(Fase, FimDoEnvio)] };
        VersaoConfiguracao versao = Pessoas.Chamadas.Publicar(declarada);
        Pessoas.Chamadas.Codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(Reidratada(declarada)));
        Chamada = Pessoas.Chamadas.Chamar(versao);
        return versao;
    }

    private EnvelopeReidratado Reidratada(ConfiguracaoDaVersaoDeTeste declarada)
    {
        EnvelopeReidratado anterior = declarada.ConfiguracaoReidratada();
        ConfiguracaoPublicada comOfertas = OfertasDeTeste.ComDistribuicao(anterior.Configuracao,
            OfertasDeTeste.DistribuicaoDoCurso(CursoId, "Física", "AC"));
        ConfiguracaoPublicada configuracao = new(comOfertas.Cronograma, comOfertas.Avaliacao, comOfertas.Vagas,
            comOfertas.Exigencias, comOfertas.Coleta, comOfertas.DivulgacaoETaxa, IdentificadorLegivel.Criar("ps-ficticio-2026").Value!)
        {
            Nome = "Processo Seletivo Fictício 2026",
        };
        return new(configuracao, anterior.Dados, anterior.HashDocumento, anterior.FusoHorario,
            anterior.Retificacao, anterior.Conformidade, anterior.DadosDeCatalogo);
    }

    private Guid ConfigurarMotivos()
    {
        LugarDaDecisao lugar = LugarDaDecisao.DaFase(Fase.TipoFaseOrigemId);
        Pessoas.Escolher(lugar, MotivoSemEnvio());
        return Pessoas.Escolher(lugar, "DOCUMENTO", DescricaoMotivoDaAvaliacao);
    }

    private static MotivoDeDecisao MotivoSemEnvio() => MotivoDeDecisao.Criar(new CamposDoMotivo(
        TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "SEM_ENVIO", DescricaoMotivoSemEnvio,
        SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo(), SentidoDoMotivo.Desfavoravel)).Value!;

    private ConvocacaoView Convocar(bool envia)
    {
        ConvocacaoView convocado = Pessoas.Chamadas.Convocar(Chamada);
        if (envia) Pessoas.Chamadas.Enviar(convocado.InscricaoId, convocado.Id);
        ConvocacaoView comCurso = convocado with { GrupoDeVagasDeOrigem = new(CursoId, "LB_EP", "Ampla") };
        Pessoas.Chamadas.Convocados[Pessoas.Chamadas.Convocados.IndexOf(convocado)] = comCurso;
        return comCurso;
    }

    private void ConcluirAvaliada()
    {
        Pessoas.Concluir(_avaliada, Documental.Id, deferida: true);
        Pessoas.Concluir(_avaliada, Entrevista.Id, deferida: true);
        Pessoas.Concluir(_avaliada, Correcao.Id, deferida: true);
    }

    private LeituraDaListaDaChamada CriarLeitura() => new(
        Pessoas.Chamadas.Localizacao(), Pessoas.Chamadas.ConferenciaDosImpedimentos(),
        new LinhasDaListaDaChamada(Inscricoes(), Pessoas.Participacao(), Pessoas.LeituraDosPareceres()),
        Pessoas.Chamadas.Vigentes, Substitute.For<INomesDasInscricoes>(), Pessoas.Chamadas.Fusos,
        NullLogger<OrigemDaListaDaChamada>.Instance);

    private IInscricaoRepository Inscricoes()
    {
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        ResumoDaInscricaoDoProcesso[] resumos = [Resumo(_semEnvio.InscricaoId, NumeroSemEnvio), Resumo(_avaliada.InscricaoId, NumeroAvaliada)];
        inscricoes.ObterResumosAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<DadosPessoaisLidosNaListagem>(), Arg.Any<CancellationToken>())
            .Returns(resumos);
        return inscricoes;
    }

    private static ResumoDaInscricaoDoProcesso Resumo(Guid id, string numero) => new(
        id, numero, SituacaoInscricao.Enviada, Guid.NewGuid(), null, null, null, null, null);

    private static LeituraDosAssinantesDaConfiguracao CadastroDeTeste()
    {
        IAssinanteReader pessoas = Substitute.For<IAssinanteReader>();
        pessoas.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView(Conta, NomeDaPessoa, UnidadesDeTeste.Cga.OrigemId, true, true)]);
        IUnidadeReader unidades = Substitute.For<IUnidadeReader>();
        unidades.ObterPorIdSemCacheAsync(UnidadesDeTeste.Cga.OrigemId, Arg.Any<CancellationToken>())
            .Returns(new UnidadeView(UnidadesDeTeste.Cga.OrigemId, "CGA", "CGA", "cga", "Unidade de teste", null, "ADMINISTRATIVA", false, null));
        return new(pessoas, unidades);
    }

    private void PermitirAcesso() =>
        Pessoas.Chamadas.Verificador.ExigirAsync(Arg.Any<PermissionRequirement>(), Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>())
            .Returns(ResultadoDoAcesso.Permitido);

    private IUnidadeDaFaseNaVersaoVigente FasesVigentes()
    {
        IUnidadeDaFaseNaVersaoVigente fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        fases.DoProcessoAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns([FaseDaVersao()]);
        return fases;
    }

    private FaseDaVersaoPublicada FaseDaVersao() => new()
    {
        Id = Fase.Id,
        TipoFaseOrigemId = Fase.TipoFaseOrigemId,
        Codigo = Fase.Chave.Valor,
        Chave = Fase.Chave.Valor,
        TipoFaseNome = Fase.TipoFaseNome,
        UnidadeResponsavelOrigemId = Fase.UnidadeResponsavel!.OrigemId,
        Periodo = new JanelaDeTempo(null, null),
        Posicao = new PosicaoDaFaseNoCronograma(1, NoMesmoMomentoDaAnterior: false),
    };
}
