namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class TermoDaBancaTests
{
    [Fact]
    public void Criar_BancasSemTermo_DeixaAsDuasPropriedadesAusentes()
    {
        BancaRequerida fase = BancasDeTeste.DeRecursosDaFase();
        BancaDaEtapa etapa = BancasDeTeste.DeRecursosDaEtapa();

        fase.TipoDocumentoDoTermoCodigo.Should().BeNull();
        fase.TipoDocumentoDoTermoOrigemId.Should().BeNull();
        etapa.TipoDocumentoDoTermoCodigo.Should().BeNull();
        etapa.TipoDocumentoDoTermoOrigemId.Should().BeNull();
    }
}
