namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.DocumentosDoResultado;

using AwesomeAssertions;

using FsCheck;
using FsCheck.Fluent;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DivisaoDoAnexoTests
{
    // Os tamanhos dos testes são sempre relativos ao limite: trocar o valor dele não os muda.
    private const int Limite = DivisaoDoAnexo.LinhasDaClassificacaoPorArquivo;

    [Fact(DisplayName = "Na classificação, o curso com até o limite de linhas cabe num arquivo, e o de uma linha a mais sai em duas partes")]
    public void Dividir_Classificacao_NasBordas() => ConferirBordas(DivisaoDoAnexo.LinhasDaClassificacaoPorArquivo);

    [Fact(DisplayName = "Na lista de espera, o curso com até o limite de linhas cabe num arquivo, e o de uma linha a mais sai em duas partes")]
    public void Dividir_ListaDeEspera_NasBordas() => ConferirBordas(DivisaoDoAnexo.LinhasDaListaDeEsperaPorArquivo);

    [Fact(DisplayName = "O mesmo anexo se divide conforme o limite informado")]
    public void Dividir_OutroLimite_OutraDivisao()
    {
        Resumo(DividirPor(3, 4, 1)).Should().Be("1/2:3 | 2/2:1 1/1:1");
        Resumo(DividirPor(2, 4, 1)).Should().Be("1/2:2 | 2/2:2 | 1/1:1");
    }

    [Theory(DisplayName = "O limite que não é positivo é recusado")]
    [InlineData(0)]
    [InlineData(-1)]
    public void Dividir_LimiteNaoPositivo_Recusa(int limite) =>
        FluentActions.Invoking(() => DividirPor(limite, 1)).Should().Throw<ArgumentOutOfRangeException>();

    [Fact(DisplayName = "Cursos menores seguidos se juntam enquanto couberem, e o que não cabe começa outro arquivo")]
    public void Dividir_CursosPequenos_JuntaEnquantoCabe() =>
        Resumo(Dividir(Limite - 2, 2, 1, Limite - 1, 2)).Should().Be($"1/1:{Limite - 2} 1/1:2 | 1/1:1 1/1:{Limite - 1} | 1/1:2");

    [Fact(DisplayName = "O curso maior que um arquivo começa o seu, e o seguinte ocupa o que sobra na última parte")]
    public void Dividir_CursoGrandeEntrePequenos_ComecaArquivoProprio() =>
        Resumo(Dividir(10, (2 * Limite) + 2, Limite - 2, 1)).Should()
            .Be($"1/1:10 | 1/3:{Limite} | 2/3:{Limite} | 3/3:2 1/1:{Limite - 2} | 1/1:1");

    [Fact(DisplayName = "O curso sem linhas aparece no arquivo, mesmo num arquivo cheio")]
    public void Dividir_CursoSemLinhas_Aparece() => Resumo(Dividir(Limite, 0)).Should().Be($"1/1:{Limite} 1/1:0");

    [Fact(DisplayName = "O anexo sem curso nenhum gera um arquivo vazio")]
    public void Dividir_SemCursos_UmArquivoVazio()
    {
        ArquivoDoAnexo<int> arquivo = Dividir().Should().ContainSingle().Which;

        (arquivo.Numero, arquivo.Total).Should().Be((1, 1));
        arquivo.Partes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Os arquivos são numerados de 1 ao total, e cada parte leva o curso dela")]
    public void Dividir_VariosArquivos_Numera()
    {
        IReadOnlyList<ArquivoDoAnexo<int>> arquivos = Dividir(Limite + 1, Limite);

        arquivos.Select(static a => (a.Numero, a.Total)).Should().Equal((1, 3), (2, 3), (3, 3));
        arquivos.SelectMany(static a => a.Partes).Select(static p => p.Curso.OfertaCursoOrigemId).Should().Equal(
            DocumentoDeTeste.CursoA, DocumentoDeTeste.CursoA, DocumentoDeTeste.CursoB);
    }

    [Fact(DisplayName = "Para quaisquer tamanhos de curso, nenhuma linha se perde, se repete ou troca de ordem, e nenhum arquivo passa do limite")]
    public void Dividir_QualquerTamanho_PreservaAsLinhas() =>
        Prop.ForAll(Tamanhos().ToArbitrary(), static tamanhos =>
        {
            IReadOnlyList<ArquivoDoAnexo<int>> arquivos = Dividir(tamanhos);
            Linhas(arquivos).Should().Equal(Enumerable.Range(0, tamanhos.Sum()));
            arquivos.Should().OnlyContain(static a => a.Partes.Sum(static p => p.Curso.Linhas.Count) <= Limite);
            Resumo(Dividir(tamanhos)).Should().Be(Resumo(arquivos));
        }).QuickCheckThrowOnFailure();

    private static void ConferirBordas(int limite)
    {
        Resumo(DividirPor(limite, 0)).Should().Be("1/1:0");
        Resumo(DividirPor(limite, 1)).Should().Be("1/1:1");
        Resumo(DividirPor(limite, limite)).Should().Be($"1/1:{limite}");
        Resumo(DividirPor(limite, limite + 1)).Should().Be($"1/2:{limite} | 2/2:1");
    }

    private static Gen<int[]> Tamanhos() =>
        Gen.Elements(0, 1, Limite / 2, Limite - 1, Limite, Limite + 1, 2 * Limite, (2 * Limite) + (Limite / 2))
            .ArrayOf().Where(static tamanhos => tamanhos.Length <= 6);

    private static IReadOnlyList<ArquivoDoAnexo<int>> Dividir(params int[] tamanhos) => DividirPor(Limite, tamanhos);

    // As linhas são numeradas em sequência por todos os cursos, para que a perda, a repetição e a troca de ordem apareçam.
    private static IReadOnlyList<ArquivoDoAnexo<int>> DividirPor(int limite, params int[] tamanhos)
    {
        int proxima = 0;
        List<CursoNoAnexo<int>> cursos = [];
        for (int indice = 0; indice < tamanhos.Length; indice++)
        {
            cursos.Add(new(IdentificadorDoCurso(indice), OfertaCursoDeTeste.Medicina, [.. Enumerable.Range(proxima, tamanhos[indice])]));
            proxima += tamanhos[indice];
        }

        return DivisaoDoAnexo.Dividir(cursos, limite);
    }

    private static Guid IdentificadorDoCurso(int indice) => indice == 0 ? DocumentoDeTeste.CursoA : DocumentoDeTeste.CursoB;

    private static IEnumerable<int> Linhas(IReadOnlyList<ArquivoDoAnexo<int>> arquivos) =>
        arquivos.SelectMany(static arquivo => arquivo.Partes).SelectMany(static parte => parte.Curso.Linhas);

    private static string Resumo(IReadOnlyList<ArquivoDoAnexo<int>> arquivos) => string.Join(" | ", arquivos.Select(static arquivo =>
        string.Join(' ', arquivo.Partes.Select(static parte => $"{parte.Numero}/{parte.Total}:{parte.Curso.Linhas.Count}"))));
}
