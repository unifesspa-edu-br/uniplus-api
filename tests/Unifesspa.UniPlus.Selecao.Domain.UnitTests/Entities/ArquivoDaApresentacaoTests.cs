namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O arquivo que o candidato envia para uma exigência: o formato e o tamanho vêm da exigência congelada, a
/// confirmação o põe em verificação, só o primeiro resultado do verificador vale e as chaves do armazenamento
/// levam só o id.
/// </summary>
public sealed class ArquivoDaApresentacaoTests
{
    private const long MegaByte = 1024 * 1024;

    private static DocumentoExigido Exigencia(
        IReadOnlyList<(string Formato, int? Teto)>? formatos = null, int? tamanhoMaximoBytes = null)
    {
        DocumentoExigido exigencia = new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(formatos is null, formatos).Value!, tamanhoMaximoBytes > 20 * MegaByte ? null : tamanhoMaximoBytes, null, null) { TamanhoHerdado = tamanhoMaximoBytes > 20 * MegaByte })
            .ComDados(null)
            .Criar().Value!;
        if (tamanhoMaximoBytes > 20 * MegaByte)
        {
            exigencia.Requisitos.AplicarPadrao(exigencia.Requisitos.FormatosPermitidos, tamanhoMaximoBytes);
        }
        return exigencia;
    }

    private static Result<ArquivoDaApresentacao> Iniciar(DocumentoExigido exigencia, string? tipoDeMidia, long tamanhoBytes) =>
        ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(Guid.CreateVersion7()), Guid.CreateVersion7(), exigencia, tipoDeMidia, tamanhoBytes, TimeProvider.System, TimeSpan.FromMinutes(15));

    [Fact(DisplayName = "O envio do candidato só produz chave no caminho dos documentos da inscrição")]
    public void IniciarPendente_ArquivoAceito_UsaOCaminhoDosDocumentosDaInscricao()
    {
        ArquivoDaApresentacao arquivo = Iniciar(Exigencia(), "application/pdf", 1024).Value!;

        new[] { arquivo.ObjectKey, arquivo.ChaveDefinitivaPrevista }.Should()
            .OnlyContain(static chave => chave.StartsWith("selecao/documentos-da-inscricao/", StringComparison.Ordinal));
    }

    [Fact]
    public void IniciarPendente_DocumentoDaCorrecao_VinculaSomenteACorrecao()
    {
        Guid id = Guid.NewGuid();
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DaCorrecaoPendente(id), Guid.NewGuid(), Exigencia(), "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.ApresentacaoId.Should().BeNull();
        arquivo.ApresentacaoDaCorrecaoPendenteId.Should().Be(id);
    }

    [Fact]
    public void IntegrarAApresentacao_ArquivoDaCorrecao_TrocaOVinculo()
    {
        DocumentoExigido exigencia = Exigencia();
        ApresentacaoDeDocumento apresentacao = ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DaCorrecaoPendente(Guid.NewGuid()), apresentacao.InscricaoId, exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.IntegrarAApresentacao(apresentacao);
        arquivo.ApresentacaoId.Should().Be(apresentacao.Id);
        arquivo.ApresentacaoDaCorrecaoPendenteId.Should().BeNull();
    }

    [Fact]
    public void JaFoiApresentado_ArquivoVerificadoNoFimDoPrazo_IndicaApresentacao()
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();
        arquivo.JaFoiApresentado.Should().BeFalse();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        arquivo.ApresentarNoFimDoPrazo(DateTimeOffset.UnixEpoch);
        arquivo.JaFoiApresentado.Should().BeTrue();
    }

    [Fact]
    public void Retirar_DocumentoDaPessoa_CopiaIdentidadeEDesvincula()
    {
        DocumentoExigido exigencia = Exigencia();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), exigencia, "FAMILIA", "pessoa-1").Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId, exigencia, "application/pdf", 1024, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15)).Value!;
        arquivo.Retirar(documento);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Retirado);
        arquivo.ApresentacaoId.Should().BeNull();
        arquivo.ExigenciaId.Should().Be(documento.ExigenciaId);
        arquivo.RecursoId.Should().Be(documento.RecursoId);
        arquivo.GrupoCodigo.Should().Be(documento.GrupoCodigo);
        arquivo.MembroId.Should().Be(documento.MembroId);
    }

    [Fact(DisplayName = "O arquivo retirado passa a substituído e conserva a exigência, o grupo e o membro")]
    public void RegistrarSubstituicao_ArquivoRetirado_PassaASubstituidoEConservaAsCopias()
    {
        ApresentacaoDeDocumento documento = DocumentoDaPessoa();
        ArquivoDaApresentacao arquivo = Retirado(documento);

        arquivo.RegistrarSubstituicao();

        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Substituido);
        arquivo.ApresentacaoId.Should().BeNull();
        arquivo.ExigenciaId.Should().Be(documento.ExigenciaId);
        arquivo.GrupoCodigo.Should().Be(documento.GrupoCodigo);
        arquivo.MembroId.Should().Be(documento.MembroId);
    }

    [Fact(DisplayName = "Arquivo que não está retirado não passa a substituído")]
    public void RegistrarSubstituicao_ArquivoNaoRetirado_Lanca()
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();

        FluentActions.Invoking(arquivo.RegistrarSubstituicao).Should().Throw<InvalidOperationException>();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
    }

    [Fact(DisplayName = "O arquivo substituído continua verificado no resultado da verificação")]
    public void ResultadoDaVerificacao_ArquivoSubstituido_ContinuaVerificado()
    {
        ApresentacaoDeDocumento documento = DocumentoDaPessoa();
        ArquivoDaApresentacao arquivo = Retirado(documento);

        arquivo.RegistrarSubstituicao();

        arquivo.ResultadoDaVerificacao().Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
    }

    [Fact(DisplayName = "Formato que a exigência não aceita é recusado já no início do envio")]
    public void IniciarPendente_FormatoForaDaExigencia_Recusa()
    {
        Result<ArquivoDaApresentacao> resultado = Iniciar(Exigencia([("PDF", null)]), "image/png", 1024);

        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().ContainSingle(e => e.Error.Code == DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia);
    }

    [Theory(DisplayName = "A exigência com formato Qualquer aceita exatamente PDF, JPEG e PNG")]
    [InlineData("application/pdf", true)]
    [InlineData("image/jpeg", true)]
    [InlineData("image/png", true)]
    [InlineData("image/gif", false)]
    [InlineData("application/zip", false)]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document", false)]
    public void IniciarPendente_QualquerFormato_AceitaSoPdfJpegEPng(string tipoDeMidia, bool aceito) =>
        Iniciar(Exigencia(), tipoDeMidia, 1024).IsSuccess.Should().Be(aceito);

    [Theory(DisplayName = "O limite é o da exigência (o menor entre o do formato e o global); o teto de 10 MB só vale quando ela não define nenhum, e nada passa de 20 MB")]
    [InlineData(null, null, 10 * MegaByte, 10 * MegaByte + 1)]
    [InlineData(2 * (int)MegaByte, null, 2 * MegaByte, 2 * MegaByte + 1)]
    [InlineData(20 * (int)MegaByte, null, 20 * MegaByte, 20 * MegaByte + 1)]
    [InlineData(50 * (int)MegaByte, null, 20 * MegaByte, 20 * MegaByte + 1)]
    [InlineData(5 * (int)MegaByte, 1 * (int)MegaByte, 1 * MegaByte, 1 * MegaByte + 1)]
    public void IniciarPendente_Tamanho_RespeitaOMenorLimite(int? tetoDaExigencia, int? tetoDoFormato, long cabe, long naoCabe)
    {
        DocumentoExigido exigencia = Exigencia([("PDF", tetoDoFormato)], tetoDaExigencia);

        Iniciar(exigencia, "application/pdf", cabe).IsSuccess.Should().BeTrue();
        Iniciar(exigencia, "application/pdf", naoCabe).Errors
            .Should().ContainSingle(e => e.Error.Code == DocumentoDaInscricaoErrorCodes.TamanhoExcedido);
    }

    [Theory]
    [InlineData(6000, "5,85 KB")]
    [InlineData(9, "9 bytes")]
    public void TamanhoExcedidoAte_LimitePequeno_UsaUnidadeAdequada(long bytes, string limite) =>
        ArquivoDaApresentacao.TamanhoExcedidoAte(bytes).Message
            .Should().Be($"O arquivo excede o tamanho máximo de {limite} que esta exigência admite.");

    [Theory(DisplayName = "Arquivo sem conteúdo declarado é recusado como vazio")]
    [InlineData(0)]
    [InlineData(-1)]
    public void IniciarPendente_TamanhoNaoPositivo_RecusaComoVazio(long tamanhoBytes) =>
        Iniciar(Exigencia(), "application/pdf", tamanhoBytes).Errors
            .Should().ContainSingle(e => e.Error.Code == DocumentoDaInscricaoErrorCodes.ArquivoVazio);

    internal static ApresentacaoDeDocumento DocumentoDaPessoa() =>
        ApresentacaoDeDocumento.Criar(Guid.NewGuid(), Guid.NewGuid(), Exigencia(), "FAMILIA", "pessoa-1").Value!;

    private static ArquivoDaApresentacao Retirado(ApresentacaoDeDocumento documento)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id),
            documento.InscricaoId, Exigencia(), "application/pdf", 1024, new RelogioFixo(DateTimeOffset.UnixEpoch), TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag-do-put\"", TimeProvider.System).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        arquivo.Retirar(documento);
        return arquivo;
    }

    internal static ArquivoDaApresentacao EmVerificacao()
    {
        ArquivoDaApresentacao arquivo = Iniciar(Exigencia(), "application/pdf", 1024).Value!;
        arquivo.Confirmar("\"etag-do-put\"", TimeProvider.System).IsSuccess.Should().BeTrue();
        return arquivo;
    }

    [Fact(DisplayName = "As chaves do armazenamento levam só o id do arquivo")]
    public void Chaves_LevamSoOIdDoArquivo()
    {
        ArquivoDaApresentacao arquivo = Iniciar(Exigencia(), "application/pdf", 1024).Value!;

        arquivo.ObjectKey.Should().Be($"selecao/documentos-da-inscricao/{arquivo.Id:D}/envio");
        arquivo.ChaveDefinitivaPrevista.Should().Be($"selecao/documentos-da-inscricao/{arquivo.Id:D}/definitivo");
    }

    [Fact(DisplayName = "Confirmar põe o arquivo em verificação com o ETag, e só o pendente pode ser confirmado")]
    public void Confirmar_PoeEmVerificacao_ESoUmaVez()
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();

        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        arquivo.ETag.Should().Be("\"etag-do-put\"");
        arquivo.Publicacoes.Should().Be(1);
        arquivo.ProximaPublicacaoEm.Should().NotBeNull();
        arquivo.Confirmar("outro", TimeProvider.System).Error!.Code
            .Should().Be(DocumentoDaInscricaoErrorCodes.StatusInvalidoParaConfirmacao);
    }

    [Theory(DisplayName = "Confirmar recusa o ETag ausente ou em branco e deixa o arquivo pendente")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Confirmar_ETagEmBranco_Recusa(string? etag)
    {
        ArquivoDaApresentacao arquivo = Iniciar(Exigencia(), "application/pdf", 1024).Value!;

        Result resultado = arquivo.Confirmar(etag!, TimeProvider.System);
        resultado.Error!.Code.Should().Be(DocumentoDaInscricaoErrorCodes.ETagObrigatorio);
        TextoSemTermosTecnicosDeTeste.Conferir(resultado.Error.Message, "Envie o arquivo de novo.");
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
    }

    [Fact(DisplayName = "O prazo da próxima publicação dobra a cada uma, até o teto")]
    public void RegistrarPublicacao_PrazoCresce_ComTeto()
    {
        PoliticaDeRepublicacao politica = new(TimeSpan.FromMinutes(10), TimeSpan.FromHours(1));
        DateTimeOffset agora = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        ArquivoDaApresentacao arquivo = Iniciar(Exigencia(), "application/pdf", 1024).Value!;
        arquivo.Confirmar("etag", new RelogioFixo(agora), politica).IsSuccess.Should().BeTrue();

        List<TimeSpan> prazos = PrazosDasPublicacoes(arquivo, agora, politica);

        prazos.Should().Equal(
            TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(40), TimeSpan.FromHours(1), TimeSpan.FromHours(1));
        arquivo.Publicacoes.Should().Be(5);
    }

    private static List<TimeSpan> PrazosDasPublicacoes(ArquivoDaApresentacao arquivo, DateTimeOffset agora, PoliticaDeRepublicacao politica)
    {
        List<TimeSpan> prazos = [arquivo.ProximaPublicacaoEm!.Value - agora];
        for (int i = 0; i < 4; i++)
        {
            arquivo.RegistrarPublicacao(new RelogioFixo(agora), politica);
            prazos.Add(arquivo.ProximaPublicacaoEm!.Value - agora);
        }

        return prazos;
    }

    [Theory(DisplayName = "O verificado diverge do declarado no formato, no tamanho e no SHA-256 que não tem 64 hexadecimais")]
    [InlineData(FormatoPermitido.Png, 1024, 'a', true)]
    [InlineData(FormatoPermitido.Pdf, 0, 'a', true)]
    [InlineData(FormatoPermitido.Pdf, 21 * MegaByte, 'a', true)]
    [InlineData(FormatoPermitido.Pdf, 1024, 'g', true)]
    [InlineData(FormatoPermitido.Pdf, 1024, 'a', false)]
    public void DivergenciaDoVerificado_ConfereFormatoTamanhoEHash(FormatoPermitido formato, long tamanho, char digito, bool diverge)
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();

        string? divergencia = arquivo.DivergenciaDoVerificado(tamanho, new string(digito, 64), formato);

        (divergencia is not null).Should().Be(diverge);
    }

    [Fact(DisplayName = "Só o primeiro resultado vale: o segundo, ainda que de outro veredicto, não altera o arquivo")]
    public void Resultado_SoOPrimeiroPrevalece()
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();

        arquivo.RegistrarVerificado(2048, new string('a', 64), FormatoPermitido.Pdf).Should().BeTrue();
        arquivo.RegistrarRecusa(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca).Should().BeFalse();
        arquivo.PedirReenvio().Should().BeFalse();

        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        arquivo.TamanhoBytes.Should().Be(2048);
        arquivo.ChaveDefinitiva.Should().Be(arquivo.ChaveDefinitivaPrevista);
        arquivo.MensagemAoCandidato.Should().BeNull();
    }

    [Theory(DisplayName = "A mensagem de recusa diz o que corrigir e nunca nomeia a ameaça")]
    [InlineData(MotivoDeRecusaDoArquivo.TamanhoExcedido, "Este arquivo passa do tamanho máximo de 10 MB para este documento. Envie um arquivo menor.")]
    [InlineData(MotivoDeRecusaDoArquivo.FormatoNaoCorresponde, "O conteúdo deste arquivo não corresponde ao formato PDF. Envie o arquivo original.")]
    [InlineData(MotivoDeRecusaDoArquivo.PdfComSenha, "Este PDF está protegido por senha. Envie o arquivo sem senha.")]
    [InlineData(MotivoDeRecusaDoArquivo.NaoPassouNaVerificacaoDeSeguranca, "Este arquivo não passou na verificação de segurança (antivírus) e não foi aceito. Envie outro arquivo.")]
    public void Recusa_MensagemDaUniReq0027(MotivoDeRecusaDoArquivo motivo, string mensagem)
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();

        arquivo.RegistrarRecusa(motivo).Should().BeTrue();

        arquivo.MensagemAoCandidato.Should().Be(mensagem);
    }

    [Fact(DisplayName = "Em verificação e a reenviar têm a mensagem própria da tela")]
    public void Mensagens_EmVerificacaoEReenvio()
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();
        arquivo.MensagemAoCandidato.Should().Be("Arquivo em verificação. Isso costuma levar poucos segundos.");

        arquivo.PedirReenvio().Should().BeTrue();

        arquivo.MensagemAoCandidato.Should().Be("Não recebemos este arquivo. Envie-o novamente.");
    }

    [Fact(DisplayName = "O arquivo confirmado consta do recurso desde a primeira versão que o inclui, qualquer que seja a verificação")]
    public void ApresentarNoRecurso_Confirmado_GuardaOPrimeiroInstante()
    {
        ArquivoDaApresentacao arquivo = EmVerificacao();
        arquivo.ApresentarNoRecurso(DateTimeOffset.UnixEpoch);
        arquivo.PedirReenvio().Should().BeTrue();

        arquivo.ApresentarNoRecurso(DateTimeOffset.UnixEpoch.AddDays(1));

        (arquivo.ApresentadoEm, arquivo.Situacao).Should().Be((DateTimeOffset.UnixEpoch, SituacaoDoArquivoDoCandidato.ReenvioNecessario));
    }

    [Fact(DisplayName = "O arquivo que a pessoa não confirmou não pode constar do recurso")]
    public void ApresentarNoRecurso_Pendente_Lanca()
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            DocumentoDoArquivo.DoPreenchimento(Guid.NewGuid()), Guid.NewGuid(), Exigencia(), "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;

        FluentActions.Invoking(() => arquivo.ApresentarNoRecurso(DateTimeOffset.UnixEpoch)).Should().Throw<InvalidOperationException>();
        arquivo.JaFoiApresentado.Should().BeFalse();
    }
}
