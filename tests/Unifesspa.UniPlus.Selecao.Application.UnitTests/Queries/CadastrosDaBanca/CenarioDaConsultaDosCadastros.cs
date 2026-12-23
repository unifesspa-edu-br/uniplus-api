namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Uma banca de análise de documentos com a pessoa designada que consulta os cadastros dela. As permissões, as versões publicadas e os
/// cadastros são os que o teste declarar.
/// </summary>
internal sealed class CenarioDaConsultaDosCadastros
{
    internal const string ChaveDaBanca = "banca_da_etapa";
    internal const int NumeroDaChamadaRecebida = 3;
    internal static readonly PessoaDaBanca Pessoa = new("emissor-de-teste", "avaliadora", "Avaliadora de teste");
    private static readonly DateTimeOffset Instante = new(2027, 2, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly TimeProvider _relogio = Substitute.For<TimeProvider>();
    private readonly DecisoesDeAcessoDeTeste _acesso;
    private readonly List<FormularioEnviado> _formularios = [];
    private readonly List<ComprovanteDoEnvio> _comprovantes = [];
    private readonly Dictionary<Guid, string> _rendaPorEnvio = [];

    internal CenarioDaConsultaDosCadastros(params PermissaoSelecao[] permissoes)
        : this(publico: null, permissoes)
    {
    }

    internal CenarioDaConsultaDosCadastros(PredicadoDnf? publico, params PermissaoSelecao[] permissoes)
        : this(BancaQueAvaliaCadastrosDeTeste.Criar(limite: 5, tipo: TipoDeBanca.AnaliseDocumental), publico, permissoes)
    {
    }

    internal CenarioDaConsultaDosCadastros(BancaDaEtapa banca, params PermissaoSelecao[] permissoes)
        : this(banca, publico: null, permissoes)
    {
    }

    private CenarioDaConsultaDosCadastros(BancaDaEtapa banca, PredicadoDnf? publico, PermissaoSelecao[] permissoes)
    {
        Banca = banca;
        Etapa = BancasDaChamadaDeTeste.Etapa(1, publico, banca);
        Documentos = new(Processo.InscricaoId);
        _acesso = new DecisoesDeAcessoDeTeste("avaliadora", permissoes).DesignadaA(banca.Id);
        Ato = new(Guid.CreateVersion7(), new UnidadeDaFase(Guid.CreateVersion7(), UnidadesDeTeste.Ceps.OrigemId), Guid.CreateVersion7(),
            VinculosDaBanca.From(Guid.CreateVersion7(), banca.Id, Etapa.Id, Guid.CreateVersion7()).Value!);
        Designacao = Designar(Pessoa);
        _usuario.Issuer.Returns(Pessoa.Emissor);
        _usuario.UserId.Returns(Pessoa.ContaId);
        _relogio.GetUtcNow().Returns(Instante);
        Designacoes.ObterEmExercicioAsync(banca.Id, Pessoa, Instante, Arg.Any<CancellationToken>())
            .ReturnsForAnyArgs(chamada => chamada.Arg<PessoaDaBanca>().ContaId == Pessoa.ContaId ? Designacao : null);
        SemCadastros();
        PrepararOsDocumentos();
    }

    private void SemCadastros()
    {
        Reader.ListarAsync(default!, default).ReturnsForAnyArgs(new PaginaDeCadastros([], null, null, null));
        Reader.ListarOrigensAsync(default!, default).ReturnsForAnyArgs([]);
        Reader.ContarEmAnaliseAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, int>());
    }

    internal CenarioDosDadosAnalisados Processo { get; } = new() { ComHabilitacao = true };
    internal DocumentosEntreguesDeTeste Documentos { get; }

    /// <summary>O envio da inscrição: só quem se inscreveu é convocado.</summary>
    internal Guid EnvioDaInscricao { get; private set; }

    internal IArquivoDoCandidatoStorage Armazenamento { get; } = Substitute.For<IArquivoDoCandidatoStorage>();
    internal ILeitorDosEnviosDasInscricoes Envios { get; } = Substitute.For<ILeitorDosEnviosDasInscricoes>();
    internal ICadastrosDaBancaReader Reader { get; } = Substitute.For<ICadastrosDaBancaReader>();
    internal IDesignacoesDeQuemAvaliaRepository Designacoes { get; } = Substitute.For<IDesignacoesDeQuemAvaliaRepository>();
    internal IMotivoDeDecisaoDoProcessoRepository Motivos { get; } = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    internal BancaDaEtapa Banca { get; }
    internal EtapaProcesso Etapa { get; }
    internal AtoAutorizadoDaBanca Ato { get; }
    internal DesignacaoNaBanca? Designacao { get; set; }
    internal IVerificadorDeAcesso Verificador => _acesso.Verificador;

    internal DesignacaoNaBanca Designar(PessoaDaBanca pessoa) =>
        DesignacaoNaBanca.Criar(Banca.Id, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, Instante);

    /// <summary>Publica a próxima versão, com a banca e os itens que ela confere.</summary>
    internal Guid Publicar(params ItemDeConferencia[] itens)
    {
        Processo.ItensDeConferencia[ChaveDaBanca] = itens;
        return Processo.Publicar([Etapa, .. OutrasEtapas], [.. Exigencias]);
    }

    /// <summary>As demais etapas da próxima versão publicada, como a de pré-análise e a biopsicossocial.</summary>
    internal List<EtapaProcesso> OutrasEtapas { get; } = [];

    /// <summary>As exigências de documento da próxima versão publicada.</summary>
    internal List<RegraDeComprovacao> Exigencias { get; } = [];

    /// <summary>O envio do formulário da habilitação na convocação informada, com a renda que a pessoa declarou nele.</summary>
    internal DateTimeOffset EnviarHabilitacao(Guid convocacaoId, string renda)
    {
        _rendaPorEnvio[Enviar(convocacaoId, "HABILITACAO")] = renda;
        return Instante;
    }

    private Guid Enviar(Guid? convocacaoId, string formulario)
    {
        FormularioEnviado enviado = new(Guid.CreateVersion7(), Processo.InscricaoId, convocacaoId, formulario);
        _formularios.Add(enviado);
        _comprovantes.Add(new(Guid.CreateVersion7(), Processo.InscricaoId, convocacaoId, convocacaoId is null ? null : formulario, Instante));
        return enviado.PreenchimentoId;
    }

    internal static ItemDeConferencia Item(string chave, int posicao, PredicadoDnf? condicao = null) =>
        ItemDeConferencia.Criar(BancasDaChamadaDeTeste.Chave(chave), $"Conferir {chave}", posicao, condicao);

    /// <summary>Um cadastro da inscrição do cenário, com a pessoa informada ou disponível.</summary>
    internal CadastroRecebido Receber(Guid versaoId, DesignacaoNaBanca? com = null, string modalidade = "LB_PPI")
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(NumeroDaChamadaRecebida).Value!, Processo.ProcessoId, versaoId),
            new(Guid.CreateVersion7(), Processo.InscricaoId, modalidade), Banca.Id, Banca.Id, Instante);
        AvaliacaoDaConvocacao avaliacao = AvaliacaoDaConvocacao.Do(encaminhamento);
        if (com is not null) avaliacao.Assumir(com, Instante);
        CadastroRecebido cadastro = new(avaliacao, encaminhamento);
        Reader.ObterAsync(Arg.Is<CadastrosVisiveis>(visiveis => visiveis.BancaId == Banca.Id), avaliacao.Id, Arg.Any<CancellationToken>()).Returns(cadastro);
        return cadastro;
    }

    internal void Listar(params CadastroRecebido[] cadastros) =>
        Reader.ListarAsync(default!, default).ReturnsForAnyArgs(new PaginaDeCadastros(cadastros, null, null, cadastros.Length));

    internal MotivoDeDecisaoDoProcesso Motivo(TipoMotivoDeDecisao tipo, string codigo, LugarDaDecisao? lugar = null)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(tipo.Codigo(), codigo, $"Descrição de {codigo}", null, SentidoDoMotivo.Desfavoravel)).Value!;
        return MotivoDeDecisaoDoProcesso.Copiar(Processo.ProcessoId, lugar ?? LugarDaDecisao.DaEtapa(Etapa.Id), origem, 1, "Justificativa interna");
    }

    internal Task<Result<ListaDeCadastrosDaBanca>> ListarAsync(FiltroDeCadastros? filtro = null) => ListarCadastrosDaBancaQueryHandler.Handle(
        new(Processo.ProcessoId, Ato, filtro ?? new(null, null, null), new(null, null, 20, PaginationDirection.Next, IncluirTotal: true)), QuemLe(),
        new ListagemDosCadastros(Reader, Processo.Configuracoes, new(Designacoes), Verificador), CancellationToken.None);

    internal Task<Result<ResumoDosCadastrosDto>> ResumirAsync() => ObterResumoDosCadastrosQueryHandler.Handle(
        new(Processo.ProcessoId, Ato), QuemLe(), new ResumoDosCadastros(Reader, Processo.Configuracoes), CancellationToken.None);

    internal Task<IReadOnlyList<DesignacaoEmExercicioDto>> ListarDesignacoesAsync() =>
        ListarDesignacoesEmExercicioQueryHandler.Handle(new(Ato), Designacoes, Reader, _relogio, CancellationToken.None);

    internal Task<Result<CadastroAbertoDto>> AbrirAsync(Guid avaliacaoId)
    {
        AcessoAoConteudoDoCadastro acesso = Conteudo();
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = Leitura();
        ConteudoLidoPelaBanca conteudos = new(Motivos, new ItensDeConferenciaDoCadastro(leitura, apuracao, acesso),
            new ItensDoCadastroAberto(new(acesso, leitura, apuracao)));
        return ObterCadastroDaBancaQueryHandler.Handle(new(Processo.ProcessoId, Ato, avaliacaoId), QuemLe(),
            new AberturaDoCadastro(Cadastros(), new(Designacoes), conteudos), CancellationToken.None);
    }

    internal Task<Result<AcessoArquivoDoCandidatoDto>> AbrirArquivoAsync(Guid avaliacaoId, Guid arquivoId, ILogger? logger = null)
    {
        AcessoAoConteudoDoCadastro acesso = Conteudo();
        (LeituraDosCadastros leitura, ApuracaoDosCadastros apuracao) = Leitura();
        EmissaoDoAcessoAoArquivo emissao = new(new DocumentosEnviadosDaInscricao(Documentos.Repositorio, Substitute.For<ICorrecaoPendenteRepository>(),
            new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()), Armazenamento, _relogio);
        return ObterAcessoAoArquivoDaAvaliacaoQueryHandler.Handle(new(Processo.ProcessoId, Ato, avaliacaoId, arquivoId), QuemLe(),
            new AberturaDoArquivoDoCadastro(Cadastros(), Documentos.Repositorio, acesso, new(new(acesso, leitura, apuracao)), emissao),
            _usuario, logger ?? NullLogger.Instance, CancellationToken.None);
    }

    private AcessoAoCadastro Cadastros() => new(Reader, Verificador, Processo.Configuracoes);

    private AcessoAoConteudoDoCadastro Conteudo() => new(Verificador, Substitute.For<IDecisoesDaRequisicao>());

    private (LeituraDosCadastros Leitura, ApuracaoDosCadastros Apuracao) Leitura() =>
        (new(Processo.Inscricoes, Convocacoes(), Envios), new(Processo.Respostas, Processo.Datas, Processo.Fuso));

    private static IConvocacaoReader Convocacoes()
    {
        IConvocacaoReader convocacoes = Substitute.For<IConvocacaoReader>();
        convocacoes.OfertasDeCursoAsync(default!, default).ReturnsForAnyArgs(
            chamada => chamada.Arg<IReadOnlyCollection<Guid>>().ToDictionary(static id => id, static _ => Guid.CreateVersion7()));
        return convocacoes;
    }

    // Toda inscrição convocada tem o envio dela.
    private void PrepararOsDocumentos()
    {
        EnvioDaInscricao = Enviar(convocacaoId: null, "INSCRICAO");
        Envios.ListarAsync(default!, default).ReturnsForAnyArgs(_ => new EnviosDasInscricoes([.. _formularios], [.. _comprovantes]));
        Envios.ListarDocumentosAsync(default!, default).ReturnsForAnyArgs(
            chamada => Documentos.Dos(chamada.Arg<IReadOnlyCollection<Guid>>()));
        Processo.Respostas.LerDosEnviosAsync(default!, default!, default).ReturnsForAnyArgs(chamada => chamada
            .Arg<IReadOnlyCollection<RespostasDeEnvios>>().ToDictionary(static envio => envio.Chave,
                envio => Processo.Lida(chamada.Arg<RespostasPedidas>(), _rendaPorEnvio
                    .Where(resposta => envio.PreenchimentoIds.Contains(resposta.Key))
                    .ToDictionary(static _ => CenarioDosDadosAnalisados.RendaDeclarada, static resposta => resposta.Value, StringComparer.Ordinal))));
    }

    private QuemLeOsCadastros QuemLe() => new(Verificador, Designacoes, new AutoriaDoAto(_usuario, _relogio));
}
