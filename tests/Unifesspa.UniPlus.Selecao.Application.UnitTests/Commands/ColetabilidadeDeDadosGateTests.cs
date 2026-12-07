namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O catálogo de dados do candidato pode reclassificar a <c>Origem</c> de um dado depois que
/// ele já virou <see cref="DadoColetado"/> — a migration que reclassificou MODALIDADE de
/// DECLARADO para CALCULADO é o caso real. Prova, nos <b>três</b> handlers que congelam
/// (ao lado de <see cref="ConformidadeLegalGateTests"/>), que um <c>DadoColetado</c> cujo dado
/// deixou de ser coletável recusa ANTES da canonicalização, e que um dado ainda coletável não
/// bloqueia a publicação. A publicação também congela o rótulo e o tipo do catálogo do dado que as
/// regras citam e nenhum formulário pergunta, e recusa antes de canonicalizar quando o catálogo não o tem.
/// </summary>
public sealed class ColetabilidadeDeDadosGateTests
{
    private static readonly string HashFixo = ProcessoSeletivoConformeBuilder.HashFixo;
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static DadoCandidatoView DadoModalidadeReclassificadaComoDerivada() => new(
        Id: Guid.CreateVersion7(),
        Codigo: "MODALIDADE",
        Nome: "Modalidade de concorrência",
        Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao),
        Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado),
        Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores),
        ValoresDominio: null,
        PontoResolucao: "INSCRICAO",
        Binding: "REGRA_DE_CALCULO:MODALIDADE",
        ValoresDominioDeclarados: null, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    // UNI-REQ-0072: categórico ESTÁTICO — os valores selecionáveis do dado
    // coletado vêm de ValoresDominioDeclarados (DadoValorDominio no catálogo real), nunca do
    // array legado ValoresDominio; todos ativos, para não disparar o gate de valor inativo.
    private static readonly IReadOnlyList<DadoValorDominioViewItem> ValoresCorRaca =
    [
        new("BRANCA", "Autodeclaração de cor/raça branca.", 0, true),
        new("PRETA", "Autodeclaração de cor/raça preta.", 1, true),
        new("PARDA", "Autodeclaração de cor/raça parda.", 2, true),
        new("AMARELA", "Autodeclaração de cor/raça amarela.", 3, true),
        new("INDIGENA", "Autodeclaração de povo indígena.", 4, true),
    ];

    private static DadoCandidatoView DadoCorRacaAindaDeclarado() => new(
        Id: Guid.CreateVersion7(),
        Codigo: "COR_RACA",
        Nome: "Cor ou raça",
        Descricao: "Descrição do dado.",
        Dominio: CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao),
        Origem: CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado),
        Cardinalidade: CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ValoresDominio: [.. ValoresCorRaca.Select(static v => v.Codigo)],
        PontoResolucao: "INSCRICAO",
        Binding: "CAMPO_FORMULARIO:COR_RACA",
        ValoresDominioDeclarados: ValoresCorRaca, FonteValores: CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DadoColetado DadoColetadoModalidade() =>
        DadoColetadoDeTeste.Coletando("MODALIDADE", 0)
            .ComRotulo("Modalidade")
            .DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .Construir();

    [Fact(DisplayName = "Publicar_ComDadoColetadoNaoMaisDeclarado_RecusaSemCanonicalizar — o gate precede a canonicalização")]
    public async Task Publicar_ComDadoColetadoNaoMaisDeclarado_RecusaSemCanonicalizar()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirItens([DadoColetadoModalidade()])
            .IsSuccess.Should().BeTrue();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, IEnumerable<object> eventos) = await ServicosComModalidadeDerivada(processo, canonicalizer).PublicarAsync(processo.Id);

        AfirmarRecusaDoDadoNaoMaisDeclarado(resposta, eventos, canonicalizer);
        processo.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho, "a publicação recusada não transita o processo");
    }

    [Fact(DisplayName = "Retificar_ComDadoColetadoNaoMaisDeclarado_RecusaSemCanonicalizar — mesmo gate na retificação")]
    public async Task Retificar_ComDadoColetadoNaoMaisDeclarado_RecusaSemCanonicalizar()
    {
        (ProcessoSeletivo processo, VersaoConfiguracao versaoAtual) = ProcessoPublicadoComDadoColetado();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, IEnumerable<object> eventos) = await ServicosComModalidadeDerivada(processo, canonicalizer)
            .ComVersaoVigente(processo, versaoAtual)
            .RetificarAsync(processo.Id);

        AfirmarRecusaDoDadoNaoMaisDeclarado(resposta, eventos, canonicalizer);
    }

    [Fact(DisplayName = "Publicar_ComDadoColetadoAindaDeclarado_Aprova — um dado ainda coletável não bloqueia a publicação")]
    public async Task Publicar_ComDadoColetadoAindaDeclarado_Aprova()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        // COR_RACA é coletado pela seção dos dados básicos do formulário de inscrição.
        processo.DefinirItens([])
            .IsSuccess.Should().BeTrue();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, IEnumerable<object> _) = await PublicarAsync(processo, ReaderCom(DadoCorRacaAindaDeclarado()), canonicalizer);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        _ = canonicalizer.Received(1).Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
    }

    private static ServicosDoCongelamentoDeTeste ServicosComModalidadeDerivada(ProcessoSeletivo processo, ISnapshotPublicacaoCanonicalizer canonicalizer) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComCanonicalizer(canonicalizer)
            .ComCatalogoDeDados(ReaderCom(DadoModalidadeReclassificadaComoDerivada()));

    private static void AfirmarRecusaDoDadoNaoMaisDeclarado(
        Result resposta, IEnumerable<object> eventos, ISnapshotPublicacaoCanonicalizer canonicalizer)
    {
        resposta.IsFailure.Should().BeTrue();
        resposta.Error!.Code.Should().Be("ProcessoSeletivo.DadoColetadoNaoMaisDeclarado");
        _ = canonicalizer.DidNotReceive().Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
        eventos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Publicar congela o rótulo e o tipo do catálogo do derivado que a regra cita e nenhum formulário pergunta")]
    public async Task Publicar_CongelaAApresentacaoDoPressupostoDerivado()
    {
        ProcessoSeletivo processo = ProcessoQueCitaOMunicipioDeResidencia();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();
        EntradaCanonicalizacao? entrada = null;
        canonicalizer.Canonicalizar(Arg.Do<EntradaCanonicalizacao>(e => entrada = e));

        (Result resposta, IEnumerable<object> _) = await PublicarAsync(
            processo, ReaderCom(DadoAtendimentoNoMunicipio(), DadoMunicipioDeResidencia("Município de residência")), canonicalizer);

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
        entrada!.DadosDeCatalogo.ApresentacaoDosPressupostos.Should().ContainKey("MUNICIPIO_RESIDENCIA")
            .WhoseValue.Should().Be(new ApresentacaoDoDado("MUNICIPIO_RESIDENCIA", "Município de residência", TipoDeCampo.Municipio));
    }

    [Fact(DisplayName = "Publicar recusa, antes de canonicalizar, o dado que a regra cita e o catálogo não tem")]
    public async Task Publicar_PressupostoSemCadastro_RecusaSemCanonicalizar()
    {
        ProcessoSeletivo processo = ProcessoQueCitaOMunicipioDeResidencia();
        ISnapshotPublicacaoCanonicalizer canonicalizer = CanonicalizerSubstituto();

        (Result resposta, IEnumerable<object> eventos) = await PublicarAsync(processo, ReaderCom(DadoAtendimentoNoMunicipio()), canonicalizer);

        resposta.Error!.Code.Should().Be("GrafoFormulario.CitaDadoNaoConhecido");
        _ = canonicalizer.DidNotReceive().Canonicalizar(Arg.Any<EntradaCanonicalizacao>());
        eventos.Should().BeEmpty();
    }

    /// <summary>O processo cujo formulário de inscrição só mostra um campo a quem mora num município.</summary>
    private static ProcessoSeletivo ProcessoQueCitaOMunicipioDeResidencia()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirItens(
        [
            DadoColetadoDeTeste.Coletando("ATENDIMENTO_NO_MUNICIPIO", 0)
                .ComRotulo("Deseja atendimento no município?")
                .ExibidoQuando(ExibicaoDeTeste.Quando("MUNICIPIO_RESIDENCIA", Operador.Igual, "1504208"))
                .Construir(),
        ]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static DadoCandidatoView DadoAtendimentoNoMunicipio() => new(
        Guid.CreateVersion7(), "ATENDIMENTO_NO_MUNICIPIO", "Atendimento no município", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.SimOuNao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null,
        "INSCRICAO", "CAMPO_FORMULARIO:ATENDIMENTO_NO_MUNICIPIO", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DadoCandidatoView DadoMunicipioDeResidencia(string nome) => new(
        Guid.CreateVersion7(), "MUNICIPIO_RESIDENCIA", nome, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null,
        "RESULTADO_FINAL", "SISTEMA:MUNICIPIO_RESIDENCIA", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Municipios), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static Task<(Result, IEnumerable<object>)> PublicarAsync(
        ProcessoSeletivo processo, IDadoCandidatoReader dadoCandidatoReader, ISnapshotPublicacaoCanonicalizer canonicalizer) =>
        ServicosDoCongelamentoDeTeste.Para(processo)
            .ComCanonicalizer(canonicalizer)
            .ComCatalogoDeDados(dadoCandidatoReader)
            .PublicarAsync(new PublicarProcessoSeletivoCommand(
                processo.Id, "001/2026", null, null,
                DocumentoEditalId: Guid.CreateVersion7(), Ato: NovoAto()));

    // ══════════════════════════════════════════════════════════════════════════════

    private static IDadoCandidatoReader ReaderCom(params DadoCandidatoView[] catalogo)
    {
        IDadoCandidatoReader reader = Substitute.For<IDadoCandidatoReader>();
        reader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com((IReadOnlyList<DadoCandidatoView>)catalogo));
        return reader;
    }

    private static ISnapshotPublicacaoCanonicalizer CanonicalizerSubstituto()
    {
        ISnapshotPublicacaoCanonicalizer canonicalizer = Substitute.For<ISnapshotPublicacaoCanonicalizer>();
        canonicalizer.Canonicalizar(Arg.Any<EntradaCanonicalizacao>())
            .Returns(new SnapshotCanonico(EnvelopeProjetavelDeTeste.Bytes, "1.1", "canonical-json/sha256@v1"));
        return canonicalizer;
    }

    private static IProcessoSeletivoRepository RepositorioDoProcesso(ProcessoSeletivo processo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return repositorio;
    }

    private static IDocumentoAPublicarRepository RepositorioDeDocumento(Guid processoSeletivoId)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(
            processoSeletivoId, FinalidadeDoDocumento.DocumentoDoEdital, "edital.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(1024, HashFixo, TimeProvider.System).IsSuccess.Should().BeTrue();

        IDocumentoAPublicarRepository repositorio = Substitute.For<IDocumentoAPublicarRepository>();
        repositorio.ObterPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(documento);
        return repositorio;
    }

    private static ITipoAtoPublicadoReader TipoDeAtoReader()
    {
        ITipoAtoPublicadoReader reader = Substitute.For<ITipoAtoPublicadoReader>();
        reader.ObterVigenteAsync("EDITAL_ABERTURA", Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new TipoAtoPublicadoView(
                Codigo: "EDITAL_ABERTURA",
                Nome: "Edital de abertura",
                CongelaConfiguracao: true,
                UnicoPorObjeto: false,
                EfeitoIrreversivel: false,
                EhResultado: false));
        return reader.ComQualquerTipoDeclarado();
    }

    private static IUserContext UsuarioAutenticado()
    {
        IUserContext contexto = Substitute.For<IUserContext>();
        contexto.UserId.Returns("user-conta-1");
        return contexto;
    }

    private static DadosDoAto NovoAto() => new(
        Orgao: "CEPS",
        Serie: "EDITAL",
        Ano: 2026,
        DataDoAto: new DateOnly(2026, 1, 1),
        Assinante: "Diretor do CEPS",
        TipoAtoCodigo: "EDITAL_ABERTURA");

    /// <summary>Processo publicado com um DadoColetado (MODALIDADE) — para os cenários de Retificar.</summary>
    private static (ProcessoSeletivo Processo, VersaoConfiguracao VersaoAtual) ProcessoPublicadoComDadoColetado()
    {
        ProcessoSeletivo processo = NovoProcessoConforme();
        processo.DefinirItens([DadoColetadoModalidade()])
            .IsSuccess.Should().BeTrue();

        DadosEdital dados = DadosEdital.Criar(
            "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)), new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), Guid.CreateVersion7()).Value!;

        VersaoConfiguracao versao = processo.Publicar(
            new CenarioDeCongelamento { Dados = dados, Documento = new DocumentoCongelado(EnvelopeCongeladoDeTeste.SemAnexos(), "1.1", "canonical-json/sha256@v1", HashFixo), AtorUsuarioContaId = "user-conta-1", Relogio = new RelogioFixo(Agora) }).Value!;
        processo.DequeueDomainEvents();

        return (processo, versao);
    }

    private static ProcessoSeletivo NovoProcessoConforme() =>
        ProcessoSeletivoConformeBuilder.Criar("PS Gate Coletabilidade");

    private sealed class RelogioFixo(DateTimeOffset instante) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instante;
    }
}
