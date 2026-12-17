namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class AssinantesDaFaseNoModeloTests
{
    private static IProperty Propriedade => ModeloDaSelecao.Propriedade(typeof(FaseCronograma), "_codigosDosAssinantes");

    [Fact]
    public void CampoDosAssinantes_Modelo_MapeiaColunaAnulavel()
    {
        Propriedade.GetColumnName().Should().Be("assinantes");
        Propriedade.GetColumnType().Should().Be("text[]");
        Propriedade.IsNullable.Should().BeTrue();
        Propriedade.GetFieldName().Should().Be("_codigosDosAssinantes");
        ModeloDaSelecao.Entidade(typeof(FaseCronograma)).FindProperty("Assinantes").Should().BeNull();
    }

    [Fact]
    public void CampoDosAssinantes_ValorAtribuidoNoContexto_PodeSerLidoNoMesmoContexto()
    {
        FaseCronograma fase = FormulariosDoDocumentoDeTeste.Fase(coletaInscricao: false);
        List<string> valores = ["conta-ficticia-b", "conta-ficticia-a", "conta-ficticia-b"];
        using MonolitoDbContext contexto = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql("Host=sem-conexao;Database=modelo").Options);
        contexto.Entry(fase).Property("_codigosDosAssinantes").CurrentValue = valores;
        ((List<string>)contexto.Entry(fase).Property("_codigosDosAssinantes").CurrentValue!).Should().Equal(valores);
    }

    [Fact]
    public void Comparador_Listas_DeveCompararConteudoEOrdem()
    {
        ValueComparer comparador = Propriedade.GetTypeMapping().Comparer;
        List<string> primeira = ["conta-ficticia-a", "conta-ficticia-b"];
        List<string> igual = ["conta-ficticia-a", "conta-ficticia-b"];
        List<string> invertida = ["conta-ficticia-b", "conta-ficticia-a"];
        comparador.Equals(primeira, igual).Should().BeTrue();
        comparador.GetHashCode(primeira).Should().Be(comparador.GetHashCode(igual));
        comparador.Equals(primeira, invertida).Should().BeFalse();
    }

    [Fact]
    public void CampoDosAssinantes_ListaAlteradaNoLugar_PreservaValorOriginal()
    {
        FaseCronograma fase = FormulariosDoDocumentoDeTeste.Fase(coletaInscricao: false);
        List<string> valores = ["conta-ficticia-a", "conta-ficticia-b"];
        using MonolitoDbContext contexto = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql("Host=sem-conexao;Database=modelo").Options);
        contexto.Entry(fase).Property("_codigosDosAssinantes").CurrentValue = valores;
        contexto.Entry(fase).State = EntityState.Unchanged;
        contexto.ChangeTracker.DetectChanges();
        valores.Add("conta-ficticia-c");
        contexto.ChangeTracker.DetectChanges();
        PropertyEntry propriedade = contexto.Entry(fase).Property("_codigosDosAssinantes");
        propriedade.IsModified.Should().BeTrue();
        ((List<string>)propriedade.OriginalValue!).Should().Equal("conta-ficticia-a", "conta-ficticia-b");
    }
}
