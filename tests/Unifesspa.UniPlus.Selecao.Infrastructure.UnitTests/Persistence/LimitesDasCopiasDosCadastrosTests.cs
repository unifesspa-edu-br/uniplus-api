namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class LimitesDasCopiasDosCadastrosTests
{
    [Theory]
    [InlineData("historicos_dos_documentos", "tipo_documento_codigo", TamanhosMaximosDosDocumentos.CodigoDoTipo)]
    [InlineData("historicos_dos_documentos", "nome_do_documento", TamanhosMaximosDosDocumentos.NomeDoTipo)]
    [InlineData("apresentacoes_de_documento", "tipo_documento_codigo", TamanhosMaximosDosDocumentos.CodigoDoTipo)]
    [InlineData("apresentacoes_de_documento", "nome_do_documento", TamanhosMaximosDosDocumentos.NomeDoTipo)]
    public void Modelo_ColunaDaCopia_UsaLimiteDaOrigem(string tabela, string coluna, int limite)
    {
        ModeloDaSelecao.PropriedadeDaColuna(tabela, coluna).GetMaxLength().Should().Be(limite);
    }
}
