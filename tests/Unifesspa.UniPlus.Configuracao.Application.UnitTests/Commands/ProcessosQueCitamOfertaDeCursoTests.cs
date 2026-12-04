namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Contracts;

public sealed class ProcessosQueCitamOfertaDeCursoTests
{
    [Theory]
    [InlineData("psr-2027", 1, 0, "1 processo seletivo: psr-2027")]
    [InlineData("psm-2027,psr-2027", 2, 0, "2 processos seletivos: psm-2027, psr-2027")]
    [InlineData("a,b,c,d,e", 7, 0, "7 processos seletivos: a, b, c, d, e e mais 2")]
    [InlineData("psm-2027,psr-2027", 2, 1, "3 processos seletivos: psm-2027, psr-2027 e mais 1 não publicado")]
    [InlineData("a,b,c,d,e", 7, 2, "9 processos seletivos: a, b, c, d, e e mais 4, dos quais 2 não publicados")]
    [InlineData("", 0, 1, "1 processo seletivo não publicado")]
    [InlineData("", 0, 3, "3 processos seletivos não publicados")]
    public void Relacao_ComCitacoes_DescreveSemIdentificarNaoPublicados(string lista, int publicados, int naoPublicados, string esperado)
    {
        ArgumentNullException.ThrowIfNull(lista);
        string[] identificadores = lista.Length == 0 ? [] : lista.Split(',');
        ProcessosQueCitamOfertaDeCurso processos = new(identificadores, publicados, naoPublicados);
        processos.Relacao().Should().Be(esperado);
    }
}
