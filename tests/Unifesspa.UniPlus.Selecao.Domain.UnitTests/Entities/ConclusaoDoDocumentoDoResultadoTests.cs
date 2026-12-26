namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoDocumentoDoResultado;

public sealed class ConclusaoDoDocumentoDoResultadoTests
{
    private static readonly (AnexoDoResultado, FormatoDeDocumento, int, int)[] EmOrdem =
    [
        (AnexoDoResultado.Classificacao, FormatoDeDocumento.Pdf, 1, 2), (AnexoDoResultado.Classificacao, FormatoDeDocumento.Pdf, 2, 2),
        (AnexoDoResultado.Classificacao, FormatoDeDocumento.Ods, 1, 1), (AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Pdf, 1, 1),
        (AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Ods, 1, 1),
    ];

    [Fact(DisplayName = "O documento concluído fica pronto com os arquivos na ordem dos anexos, dos formatos e das partes")]
    public void Concluir_TodasAsPartes_FicaProntoComOsArquivosEmOrdem()
    {
        Guid inscricao = Guid.CreateVersion7();
        ArquivoGerado segunda = Arquivo(parte: 2, total: 2, inscricoes: inscricao);
        DocumentoDoResultado documento = Pedido();

        documento.Concluir(
            [Planilha(AnexoDoResultado.ListaDeEspera), Arquivo(AnexoDoResultado.ListaDeEspera), Planilha(), segunda, Arquivo(parte: 1, total: 2)],
            GeradoEm.AddTicks(5)).Should().BeTrue();

        (documento.Situacao, documento.Falha, documento.GeradoEm).Should().Be((SituacaoDoDocumentoDoResultado.Pronto, null, GeradoEm));
        documento.Arquivos.Select(static a => (a.Anexo, a.Formato, a.Parte, a.TotalDePartes)).Should().Equal(EmOrdem);
        documento.Arquivos.Should().OnlyContain(arquivo => arquivo.DocumentoDoResultadoId == documento.Id);
        documento.Arquivos[1].DocumentoAPublicarId.Should().Be(segunda.Documento.Id);
        documento.Arquivos[1].InscricaoIds.Should().Equal(inscricao);
        documento.Arquivos[3].InscricaoIds.Should().BeEmpty();
    }

    // Cada caso leva as planilhas certas, para a recusa vir só do defeito descrito.
    public static TheoryData<string, ArquivoGerado[]> PartesQueNaoFormamOsAnexos => new()
    {
        { "nenhum arquivo", [] },
        { "falta a lista de espera", [Arquivo(), Planilha()] },
        { "falta a classificação", [Arquivo(AnexoDoResultado.ListaDeEspera), Planilha(AnexoDoResultado.ListaDeEspera)] },
        { "falta a segunda parte", ComAsPlanilhas(Arquivo(parte: 1, total: 2), Arquivo(AnexoDoResultado.ListaDeEspera)) },
        { "falta a primeira parte", ComAsPlanilhas(Arquivo(parte: 2, total: 2), Arquivo(AnexoDoResultado.ListaDeEspera)) },
        { "parte repetida", ComAsPlanilhas(Arquivo(parte: 1, total: 2), Arquivo(parte: 1, total: 2), Arquivo(AnexoDoResultado.ListaDeEspera)) },
        { "parte zero", ComAsPlanilhas(Arquivo(parte: 0, total: 1), Arquivo(AnexoDoResultado.ListaDeEspera)) },
        { "totais diferentes no mesmo anexo", ComAsPlanilhas(Arquivo(parte: 1, total: 2), Arquivo(parte: 2, total: 3), Arquivo(AnexoDoResultado.ListaDeEspera)) },
        { "só um dos anexos completo", ComAsPlanilhas(Arquivo(), Arquivo(AnexoDoResultado.ListaDeEspera, 1, 2)) },
        { "anexo de outra origem", [.. Completos(), Arquivo(AnexoDoResultado.ResultadoDaHabilitacao), Planilha(AnexoDoResultado.ResultadoDaHabilitacao)] },
    };

    public static TheoryData<string, ArquivoGerado[]> FormatosQueNaoFormamOsAnexos => new()
    {
        { "falta a planilha de um anexo", [Arquivo(), Arquivo(AnexoDoResultado.ListaDeEspera), Planilha()] },
        { "falta o PDF de um anexo", [Arquivo(), Planilha(), Planilha(AnexoDoResultado.ListaDeEspera)] },
        { "planilha repetida", [.. Completos(), Planilha()] },
    };

    [Theory(DisplayName = "Anexo sem todas as partes, uma vez cada, não conclui o documento")]
    [MemberData(nameof(PartesQueNaoFormamOsAnexos), DisableDiscoveryEnumeration = true)]
    [MemberData(nameof(FormatosQueNaoFormamOsAnexos), DisableDiscoveryEnumeration = true)]
    public void Concluir_PartesIncompletas_RecusaSemMudar(string caso, ArquivoGerado[] arquivos) =>
        ConferirRecusa(arquivos, caso);

    [Fact(DisplayName = "Arquivo de outro processo, ainda não gravado ou enviado por uma pessoa não entra no documento")]
    public void Concluir_ArquivoQueNaoEDoResultado_RecusaSemMudar()
    {
        DocumentoAPublicar naoGravado = DocumentoAPublicar.IniciarGerado(Processo, "Anexo I", FormatoDeDocumento.Pdf, PrazoAte);
        DocumentoAPublicar enviado = DocumentoAPublicar.IniciarPendente(
            Processo, FinalidadeDoDocumento.AnexoDoEdital, "Anexo I", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        enviado.EnviarParaVerificacao("etag").IsSuccess.Should().BeTrue();
        enviado.RegistrarVerificado(10, new string('a', 64), GeradoEm, enviado.ChaveDefinitivaPrevista).Should().BeTrue();

        ConferirRecusa(ComAsPlanilhas(Arquivo(documento: Gravado(Guid.CreateVersion7())), Arquivo(AnexoDoResultado.ListaDeEspera)), "outro processo");
        ConferirRecusa(ComAsPlanilhas(Arquivo(documento: naoGravado), Arquivo(AnexoDoResultado.ListaDeEspera)), "ainda não gravado");
        ConferirRecusa(ComAsPlanilhas(Arquivo(documento: enviado), Arquivo(AnexoDoResultado.ListaDeEspera)), "enviado por uma pessoa");
        ConferirRecusa(ComAsPlanilhas(Arquivo(), Arquivo(AnexoDoResultado.ListaDeEspera, documento: naoGravado)), "só o segundo arquivo não gravado");
    }

    [Fact(DisplayName = "A geração que chega ao prazo não fica pronta, e ainda registra a falha")]
    public void Concluir_NoPrazo_NaoConcluiERegistraAFalha()
    {
        DocumentoDoResultado documento = Pedido();

        documento.Concluir(Completos(), PrazoAte).Should().BeFalse();

        (documento.Situacao, documento.GeradoEm, documento.Arquivos.Count).Should().Be((SituacaoDoDocumentoDoResultado.EmGeracao, null, 0));
        documento.Falhar(FalhaNaGeracaoDoDocumento.TempoEsgotado).Should().BeTrue();
        (documento.Situacao, documento.Falha).Should().Be((SituacaoDoDocumentoDoResultado.Falhou, FalhaNaGeracaoDoDocumento.TempoEsgotado));
    }

    [Fact(DisplayName = "O mesmo arquivo não entra duas vezes no documento")]
    public void Concluir_ArquivoRepetido_RecusaSemMudar()
    {
        DocumentoAPublicar gravado = Gravado();

        ConferirRecusa(ComAsPlanilhas(Arquivo(documento: gravado), Arquivo(AnexoDoResultado.ListaDeEspera, documento: gravado)), "arquivo repetido");
    }

    private static ArquivoGerado[] ComAsPlanilhas(params ArquivoGerado[] pdfs) =>
        [.. pdfs, Planilha(), Planilha(AnexoDoResultado.ListaDeEspera)];

    private static void ConferirRecusa(ArquivoGerado[] arquivos, string caso)
    {
        DocumentoDoResultado documento = Pedido();

        documento.Invoking(d => d.Concluir(arquivos, GeradoEm)).Should().Throw<ArgumentException>(caso);

        (documento.Situacao, documento.GeradoEm).Should().Be((SituacaoDoDocumentoDoResultado.EmGeracao, null), caso);
        documento.Arquivos.Should().BeEmpty(caso);
    }
}
