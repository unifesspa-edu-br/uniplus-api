namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Persistence.Apoio;

public sealed class CodigosAdmitidosNoComentarioTests
{
    [Fact(DisplayName = "Sem declaração, lista todos os códigos")]
    public void Configurar_SemDeclaracao_ListaTodosOsCodigos()
    {
        IModel modelo = ModeloSintetico.Construir(c => c.Entity<Turma>());
        Propriedade(modelo).GetComment().Should().Be("Códigos: EM_SALA, A_DISTANCIA.");
    }

    [Fact(DisplayName = "Na segunda passagem, mantém somente a lista de códigos admitidos")]
    public void Configurar_ComDeclaracaoRepetida_ListaSomenteOsCodigosAdmitidos()
    {
        IModel modelo = ModeloSintetico.Construir(c =>
        {
            c.Entity<Turma>().Property(t => t.Substituta).HasComment("Descrição.").AdmiteSomente([FormatoDeAula.Remoto]);
            c.ConfigurarConversaoDosEnumsDeContrato();
        });

        PropriedadeSubstituta(modelo).GetComment().Should().Be("Descrição. Código: A_DISTANCIA.");
        PropriedadeSubstituta(modelo).FindAnnotation("UniPlus:CodigosAdmitidos")!.Value.Should().Be("A_DISTANCIA");
    }

    [Fact(DisplayName = "Valor não declarado no enum impede a montagem do modelo")]
    public void Configurar_ComValorNaoDeclarado_RecusaMontagemDoModelo()
    {
        Action montar = () => ModeloSintetico.Construir(c =>
            c.Entity<Turma>().Property(t => t.Substituta).AdmiteSomente([(FormatoDeAula)999]));

        montar.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static IProperty Propriedade(IModel modelo) => modelo.Entidade(typeof(Turma)).Propriedade(nameof(Turma.Modalidade));

    private static IProperty PropriedadeSubstituta(IModel modelo) =>
        modelo.Entidade(typeof(Turma)).Propriedade(nameof(Turma.Substituta));
}
