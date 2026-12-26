namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A avaliação da inscrição na forma que o candidato recebe: os documentos agrupados pelas fases do
/// cronograma da versão fixada, só os que se aplicam ou podem se aplicar, com o formulário de cada um
/// (UNI-REQ-0069, UNI-REQ-0077).
/// </summary>
public sealed class ProjecaoDaAvaliacaoDaInscricaoTests
{
    private static readonly Guid ProcessoId = Guid.CreateVersion7();
    private static readonly FaseCronograma FaseDaInscricao = Fase(1, "INSCRICAO");
    private static readonly FaseCronograma FaseDaHabilitacao = Fase(3, "HABILITACAO");

    [Fact(DisplayName = "Sem fase pedida, vêm todas as fases na ordem do cronograma, cada exigência na sua, e a não exigida não vem")]
    public void SemFase_TodasAsFasesSemONaoExigido()
    {
        DocumentosDasDuasFases documentos = DocumentosDasDuasFases.Novos();

        AvaliacaoDaInscricaoDto avaliacao = Projetar(documentos.ComAsSituacoesDaAvaliacao(), faseId: null).Value!;

        avaliacao.Documentos.Fases.Select(static f => f.Codigo).Should().Equal("INSCRICAO", "HABILITACAO");
        avaliacao.Documentos.Fases[0].Documentos.Select(static d => (d.ExigenciaId, d.FormularioCodigo, d.Situacao.Codigo)).Should().Equal(
            [(documentos.DaInscricao.Id, "INSCRICAO", "PENDENTE"), (documentos.DaIsencao.Id, "ISENCAO_TAXA", "PODE_SER_EXIGIDO")],
            "a isenção na mesma fase aparece como da isenção, e não como exigência da inscrição");
        avaliacao.Documentos.Fases[1].Documentos.Select(static d => d.Situacao.Codigo).Should().Equal("DEPENDE_DE_FASE_POSTERIOR");
    }

    [Fact(DisplayName = "Com a fase pedida, vêm só os documentos dela; fase fora do cronograma da versão é não encontrada")]
    public void ComFase_SoAFase_FaseDesconhecida_NaoEncontrada()
    {
        (DocumentoExigido, SituacaoDoDocumento)[] documentos =
        [
            (Documento(FaseDaInscricao, PapelDoFormularioDeTeste.Inscricao), SituacaoDoDocumento.Pendente),
            (Documento(FaseDaHabilitacao, PapelDoFormularioDeTeste.Habilitacao), SituacaoDoDocumento.Pendente),
        ];

        Projetar(documentos, FaseDaHabilitacao.Id).Value!.Documentos.Fases.Select(static f => f.Codigo).Should().Equal("HABILITACAO");
        Result<AvaliacaoDaInscricaoDto> recusa = Projetar(documentos, Guid.CreateVersion7());

        recusa.Error!.Code.Should().Be(InscricaoErrorCodes.FaseNaoEncontrada);
        recusa.Error.Message.Should().Be("A fase pedida deve ser uma das fases do cronograma da versão do formulário que a inscrição fixou.");
        recusa.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
    }

    [Fact(DisplayName = "Com a fase pedida, a pendência de outra fase não vem: ela não muda nada na fase pedida")]
    public void ComFase_SemPendenciaDeOutraFase()
    {
        (DocumentoExigido, SituacaoDoDocumento)[] documentos =
        [
            (Documento(FaseDaInscricao, PapelDoFormularioDeTeste.Inscricao), SituacaoDoDocumento.Pendente),
            (Documento(FaseDaHabilitacao, PapelDoFormularioDeTeste.Habilitacao), SituacaoDoDocumento.PodeSerExigido),
        ];
        Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>> pendencias = new()
        {
            [FaseDaHabilitacao.Id] = [new PendenciaDaAvaliacao("PEDIU_FATOR", "Pediu o Fator?", "DADOS")],
        };

        Projetar(documentos, FaseDaInscricao.Id, pendencias).Value!.Documentos.Fases.Single().Pendencias.Should().BeEmpty();
        Projetar(documentos, faseId: null, pendencias).Value!.Documentos.Fases.Single(static f => f.Codigo == "HABILITACAO")
            .Pendencias.Select(static p => p.DadoCodigo).Should().Equal("PEDIU_FATOR");
    }

    [Theory(DisplayName = "O documento só sai como dispensado quando a dispensa não depende de quem são as pessoas ainda não informadas")]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void Documento_DispensadoPeloGrupo(bool dispensado, bool aguardaPessoas, bool naResposta)
    {
        DocumentoExigido documento = Documento(FaseDaInscricao, PapelDoFormularioDeTeste.Inscricao);
        DocumentoAvaliado avaliado = new(documento, SituacaoDoDocumento.Pendente, null, null, [], null, DispensadoPeloGrupo: dispensado) { DispensaAguardaPessoas = aguardaPessoas };

        ResultadoDaAvaliacaoDaInscricao resultado = FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Documentos = new DocumentosDaInscricao([avaliado], new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), []),
        };

        AvaliacaoDaInscricaoDto avaliacao = ProjecaoDaAvaliacaoDaInscricao
            .Projetar(resultado, ContextoDeTeste(), Substitute.For<IEnderecoNoAcervoPublico>(), ArquivosVazios()).Value!;

        avaliacao.Documentos.Fases.SelectMany(static f => f.Documentos).Should().ContainSingle().Which.DispensadoPeloGrupo.Should().Be(naResposta);
    }

    [Fact(DisplayName = "O documento traz ao portal os formatos, o limite efetivo, a quantidade mínima e os arquivos enviados da própria exigência e ocorrência")]
    public void Documento_TrazOQueOPortalPrecisaParaEnviar()
    {
        ExigenciasComArquivoEnviado cenario = ExigenciasComArquivoEnviado.Novas();

        IReadOnlyList<DocumentoDaInscricaoDto> documentos = cenario.DocumentosDaFaseDaInscricao();

        DocumentoDaInscricaoDto projetado = documentos.Single(d => d.ExigenciaId == cenario.Laudo.Id);
        projetado.Modelo.Should().BeNull();
        projetado.Situacao.Codigo.Should().Be("SATISFEITA");
        projetado.FormatosAceitos.Select(f => f.Codigo).Should().Equal("PDF", "JPEG");
        projetado.TamanhoMaximoBytes.Should().Be(1_000_000, "o menor limite efetivo entre os formatos aceitos");
        projetado.QuantidadeMinima.Should().Be(1);
        projetado.Arquivos.Should().Equal(cenario.ArquivoDoLaudo);
        documentos.Single(d => d.ExigenciaId == cenario.Outro.Id).FormatosAceitos.Select(f => f.Codigo).Should().Equal("PDF", "JPEG", "PNG");
        documentos.Single(d => d.ExigenciaId == cenario.Outro.Id).TamanhoMaximoBytes.Should().Be(ArquivoDaApresentacao.TetoDoSistemaBytes);
    }

    [Fact]
    public void Projetar_ModeloDaVersaoFixada_DevolveArquivosDoAcervo()
    {
        DocumentosDasDuasFases cenario = DocumentosDasDuasFases.Novos();
        DocumentoExigido documento = cenario.ComAsSituacoesDaAvaliacao().First().Item1;
        ModeloDaExigencia modelo = new(Guid.NewGuid(), "Declaração", [
            new(FormatoDoArquivoDoModelo.Pdf, 123, new string('a', 64), "modelos/a"),
            new(FormatoDoArquivoDoModelo.Docx, 456, new string('b', 64), "modelos/b")]);
        IEnderecoNoAcervoPublico acervo = Substitute.For<IEnderecoNoAcervoPublico>();
        acervo.De(Arg.Any<string>()).Returns(static chamada => new Uri($"https://acervo.teste/{chamada.Arg<string>()}"));
        ContextoDaVersaoFixada contexto = ContextoDeTeste() with { ModelosDasExigencias = new Dictionary<Guid, ModeloDaExigencia> { [documento.Id] = modelo } };
        Result<AvaliacaoDaInscricaoDto> resultado = ProjecaoDaAvaliacaoDaInscricao.Projetar(ResultadoDaAvaliacao(cenario.ComAsSituacoesDaAvaliacao(), null), contexto, acervo, ArquivosVazios());
        ModeloDocumentalCertameDto projetado = resultado.Value!.Documentos.Fases.SelectMany(f => f.Documentos).Single(d => d.ExigenciaId == documento.Id).Modelo!;
        projetado.Nome.Should().Be("Declaração");
        projetado.Arquivos.Select(a => (a.Formato.Codigo, a.TamanhoBytes, a.UrlDownload.ToString())).Should().Equal(
            ("PDF", 123L, "https://acervo.teste/modelos/a"), ("DOCX", 456L, "https://acervo.teste/modelos/b"));
    }

    private static Result<AvaliacaoDaInscricaoDto> Projetar(
        IEnumerable<(DocumentoExigido Documento, SituacaoDoDocumento Situacao)> documentos,
        Guid? faseId,
        IReadOnlyDictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>? pendencias = null,
        ArquivosDaInscricao? arquivos = null)
    {
        ResultadoDaAvaliacaoDaInscricao resultado = ResultadoDaAvaliacao(documentos, pendencias);
        IEnderecoNoAcervoPublico acervo = Substitute.For<IEnderecoNoAcervoPublico>();
        acervo.De(Arg.Any<string>()).Returns(static chamada => new Uri($"https://acervo.teste/{chamada.Arg<string>()}"));

        return ProjecaoDaAvaliacaoDaInscricao.Projetar(resultado, ContextoDeTeste(), acervo, arquivos ?? ArquivosVazios(), faseId);
    }

    private static ArquivosDaInscricao ArquivosVazios() => ArquivosDaInscricao.Criar(
        new Dictionary<Guid, IDocumentoDaInscricao>(), [], null, new Dictionary<Guid, string>(),
        PermissaoDeTeste());

    private static PermissaoParaAlterarArquivos PermissaoDeTeste()
    {
        Inscricao inscricao = new CenarioDosDocumentosDaInscricaoDeTeste().Rascunho();
        CorrecoesDaInscricao correcoes = new(inscricao.Id, new Dictionary<string, Guid>(), []);
        return new PermissaoParaAlterarArquivos(inscricao, correcoes, null, null, null, new Dictionary<string, DomainError?>());
    }

    private static ResultadoDaAvaliacaoDaInscricao ResultadoDaAvaliacao(
        IEnumerable<(DocumentoExigido Documento, SituacaoDoDocumento Situacao)> documentos,
        IReadOnlyDictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>? pendencias) =>
        FormularioDeTeste.AvaliacaoSemOcultos with
        {
            Documentos = new DocumentosDaInscricao(
                [.. documentos.Select(static d => new DocumentoAvaliado(d.Documento, d.Situacao, null, null, [], null))],
                pendencias ?? new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), []),
        };

    private static ContextoDaVersaoFixada ContextoDeTeste()
    {
        ConfiguracaoAvaliavel configuracao = new(
            new DefinicaoFormulario([], [], []),
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
            RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada([]),
            [], [], [],
            [FaseDaHabilitacao, FaseDaInscricao], [])
        {
            FormulariosDeRecurso = new HashSet<CodigoDoFormulario>(),
            FormulariosAvaliados = [],
        };

        return new ContextoDaVersaoFixada(
            [], new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal), RespostasAdmitidasVazias(),
            configuracao, configuracao, null, []);
    }

    private static RespostasAdmitidas RespostasAdmitidasVazias() =>
        new(
            new Dictionary<string, DefinicaoDaResposta>(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
            new HashSet<Guid>(),
            new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);

    private static DocumentoExigido Documento(FaseCronograma fase, PapelDoFormularioDeTeste papel) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(fase.Id)
            .ComTipo("COMPROVANTE", "Comprovante", "CAT")
            .NoFormulario(papel)
            .Criar().Value!;

    private static FaseCronograma Fase(int ordem, string codigo) =>
        FaseCronograma.Reidratar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
            Guid.CreateVersion7(),
            OrigensDoTipoDeFaseDeTeste.Da(
                Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: ordem == 1, coletaSolicitacaoIsencao: false),
            new DecisoesDeCronogramaDaFase(ordem, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([], RegraRecurso: null),
            []);

    /// <summary>Os quatro documentos do cenário: dois da inscrição (um deles de isenção), um dispensado e um da habilitação.</summary>
    private sealed record DocumentosDasDuasFases(
        DocumentoExigido DaInscricao, DocumentoExigido DaIsencao, DocumentoExigido Dispensado, DocumentoExigido DaHabilitacao)
    {
        internal static DocumentosDasDuasFases Novos() => new(
            Documento(FaseDaInscricao, PapelDoFormularioDeTeste.Inscricao),
            Documento(FaseDaInscricao, PapelDoFormularioDeTeste.IsencaoTaxa),
            Documento(FaseDaInscricao, PapelDoFormularioDeTeste.Inscricao),
            Documento(FaseDaHabilitacao, PapelDoFormularioDeTeste.Habilitacao));

        internal (DocumentoExigido, SituacaoDoDocumento)[] ComAsSituacoesDaAvaliacao() =>
        [
            (DaHabilitacao, SituacaoDoDocumento.DependeDeFasePosterior),
            (DaInscricao, SituacaoDoDocumento.Pendente),
            (DaIsencao, SituacaoDoDocumento.PodeSerExigido),
            (Dispensado, SituacaoDoDocumento.NaoExigido),
        ];
    }

    /// <summary>Uma exigência com formatos e limites próprios e com arquivo enviado, ao lado de outra sem nenhum dos dois.</summary>
    private sealed record ExigenciasComArquivoEnviado(DocumentoExigido Laudo, DocumentoExigido Outro, ArquivoDaApresentacaoDto ArquivoDoLaudo, ArquivosDaInscricao Arquivos)
    {
        internal static ExigenciasComArquivoEnviado Novas()
        {
            DocumentoExigido laudo = LaudoComLimites();
            DocumentoExigido outro = Documento(FaseDaInscricao, PapelDoFormularioDeTeste.Inscricao);
            (ApresentacaoDeDocumento apresentacao, ArquivoDaApresentacao arquivo) = Enviar(laudo);
            (ApresentacaoDeDocumento outraApresentacao, ArquivoDaApresentacao outroArquivo) = Enviar(outro);
            ArquivosDaInscricao arquivos = ArquivosDaInscricao.Criar(
                new Dictionary<Guid, IDocumentoDaInscricao> { [apresentacao.Id] = apresentacao, [outraApresentacao.Id] = outraApresentacao },
                [arquivo, outroArquivo], null, new Dictionary<Guid, string>(),
                PermissaoDeTeste());
            return new ExigenciasComArquivoEnviado(laudo, outro, ArquivoDaApresentacaoDto.De(arquivo, apresentacao, "Arquivo 1", false, false), arquivos);
        }

        private static DocumentoExigido LaudoComLimites() => DocumentoExigidoDeTeste.Novo()
            .NaFase(FaseDaInscricao.Id)
            .ComTipo("LAUDO", "Laudo", "CAT")
            .ComFormatos(FormatosPermitidos.Criar(false, [("PDF", 1_000_000), ("JPEG", 3_000_000)]).Value!)
            .ComTamanhoMaximo(2_000_000)
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

        private static (ApresentacaoDeDocumento, ArquivoDaApresentacao) Enviar(DocumentoExigido exigencia)
        {
            Guid inscricaoId = Guid.CreateVersion7();
            ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(inscricaoId, Guid.CreateVersion7(), exigencia, null, null).Value!;
            RelogioFixo relogio = new(DateTimeOffset.UnixEpoch);
            ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(apresentacao.Id), inscricaoId, exigencia, "application/pdf", 10, relogio, TimeSpan.FromMinutes(15)).Value!;
            arquivo.Confirmar("\"etag\"", relogio);
            arquivo.RegistrarVerificado(10, new string('a', 64), FormatoPermitido.Pdf);
            return (apresentacao, arquivo);
        }

        internal IReadOnlyList<DocumentoDaInscricaoDto> DocumentosDaFaseDaInscricao() =>
            Projetar(
                [(Laudo, SituacaoDoDocumento.Satisfeita), (Outro, SituacaoDoDocumento.Pendente)],
                faseId: null,
                arquivos: Arquivos)
                .Value!.Documentos.Fases.Single(static f => f.Codigo == "INSCRICAO").Documentos;
    }
}
