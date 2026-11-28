namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// A importação do resultado do documento é copiada como foi escrita e passa pela leitura do domínio: cada recusa de forma aponta o
/// campo da importação, e a primeira fase é ligada à fase que a leitura do cronograma adotou, pelo identificador dela.
/// </summary>
public sealed class ImportacaoDoResultadoLidaTests
{
    private static FasesLidas Fases(params string[] chavesComTipoInexistente) => LeituraDasFases.Ler(
        [
            Fase(0, "fase_resultado", "RESULTADO"),
            Fase(1, "fase_matricula", "INSCRICAO"),
            .. chavesComTipoInexistente.Select(static (chave, indice) => Fase(2 + indice, chave, "TIPO_DE_FASE_QUE_O_CADASTRO_NAO_TEM")),
        ],
        Cadastros());

    private static ImportacaoNoDocumento Bloco(string? primeiraFaseChave, params RelatorioInformado[] relatorios) => new(relatorios, primeiraFaseChave);

    private static string[] Codigos(ImportacaoDoResultadoLida lida) =>
        [.. lida.Origem.PartesRecusadas.Select(static parte => parte.Causa.Error.Code)];

    private static string[] Campos(ImportacaoDoResultadoLida lida) =>
        [.. lida.Origem.PartesRecusadas.Select(static parte => parte.Causa.Field!)];

    [Fact(DisplayName = "O documento sem o bloco da importação fica sem declaração e sem recusa")]
    public void BlocoAusente_FicaSemDeclaracao()
    {
        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(null, Fases(), inscricaoPeloSistema: false);

        lida.Declaracao.Should().BeNull();
        lida.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O bloco sem relatório e sem primeira fase é o processo por declarar, sem recusa")]
    public void BlocoVazio_PorDeclararSemRecusa()
    {
        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(Bloco(null), Fases(), inscricaoPeloSistema: false);

        lida.Declaracao.Should().BeNull();
        lida.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O bloco copia os relatórios na ordem escrita e liga a primeira fase ao identificador da fase adotada")]
    public void Bloco_LigaAPrimeiraFaseAoIdentificadorAdotado()
    {
        FasesLidas fases = Fases();

        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(
            Bloco("fase_matricula", new RelatorioInformado("INEP_RETORNO_ENEM", "v1")), fases, inscricaoPeloSistema: false);

        lida.Declaracao!.PrimeiraFaseDepoisDaImportacaoId.Should().Be(fases.IdPelaChave["fase_matricula"]);
        lida.Origem.PartesRecusadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase que o cronograma do documento não traz é recusada no campo da primeira fase")]
    public void FaseForaDoCronograma_ApontaOCampoDaFase()
    {
        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(
            Bloco("fase_inexistente", new RelatorioInformado("INEP_RETORNO_ENEM", "v1")), Fases(), inscricaoPeloSistema: false);

        lida.Declaracao.Should().BeNull();
        Codigos(lida).Should().Equal(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente);
        Campos(lida).Should().Equal("/importacao/primeiraFaseDepoisDaImportacaoChave");
    }

    [Fact(DisplayName = "A fase que a leitura recusou não é apontada como fora do cronograma: ela já tem a causa dela")]
    public void FaseRecusadaPelaLeitura_NaoEFaseForaDoCronograma()
    {
        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(
            Bloco("fase_recusada", new RelatorioInformado("INEP_RETORNO_ENEM", "v1")), Fases("fase_recusada"), inscricaoPeloSistema: false);

        Codigos(lida).Should().NotContain(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente);
    }

    [Fact(DisplayName = "O leiaute repetido e o relatório sem versão são recusados com o código do domínio")]
    public void FormaInvalida_RecusaComOCodigoDoDominio()
    {
        ImportacaoDoResultadoLida repetido = ImportacaoDoResultadoLida.Ler(
            Bloco(null, new RelatorioInformado("A", "v1"), new RelatorioInformado("A", "v2")), Fases(), inscricaoPeloSistema: false);
        ImportacaoDoResultadoLida semVersao = ImportacaoDoResultadoLida.Ler(
            Bloco(null, new RelatorioInformado("A", null)), Fases(), inscricaoPeloSistema: false);

        Codigos(repetido).Should().Contain(ImportacaoDoResultadoErrorCodes.RelatorioRepetido);
        Codigos(semVersao).Should().Contain(ImportacaoDoResultadoErrorCodes.RelatorioSemLeiaute);
    }

    [Fact(DisplayName = "O processo com inscrição pelo sistema que declara importação recebe só a recusa de origem, mesmo com relatório inválido")]
    public void InscricaoPeloSistema_RecebeSoARecusaDeOrigem()
    {
        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(
            Bloco("fase_inexistente", new RelatorioInformado("MEU LEIAUTE", null)), Fases(), inscricaoPeloSistema: true);

        lida.Declaracao.Should().BeNull();
        Codigos(lida).Should().Equal(ImportacaoDoResultadoErrorCodes.EmInscricaoPeloSistema);
        Campos(lida).Should().Equal("/importacao");
    }

    [Fact(DisplayName = "O processo com inscrição pelo sistema sem declaração de importação não tem recusa")]
    public void InscricaoPeloSistema_SemDeclaracao_SemRecusa() =>
        ImportacaoDoResultadoLida.Ler(Bloco(null), Fases(), inscricaoPeloSistema: true).Origem.PartesRecusadas.Should().BeEmpty();

    [Theory(DisplayName = "O código do leiaute fora da forma de código de catálogo é recusado como relatório sem leiaute")]
    [InlineData("MEU LEIAUTE")]
    [InlineData("LEIAUTÉ")]
    [InlineData("01234567-89ab-cdef-0123-456789abcdef")]
    public void CodigoForaDaForma_RecusaComoRelatorioSemLeiaute(string codigo)
    {
        ImportacaoDoResultadoLida lida = ImportacaoDoResultadoLida.Ler(
            Bloco(null, new RelatorioInformado(codigo, "v1")), Fases(), inscricaoPeloSistema: false);

        Codigos(lida).Should().Equal(ImportacaoDoResultadoErrorCodes.RelatorioSemLeiaute);
    }
}
