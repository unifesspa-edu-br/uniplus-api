namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Assinantes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class FasesComAssinantesAConferirTests
{
    [Theory]
    [InlineData("igual", false)]
    [InlineData("ordem", true)]
    [InlineData("unidade", false)]
    [InlineData("nova", true)]
    [InlineData("publicacao", true)]
    public void Selecionar_ConformeMudancaDaLista_ConfereSomenteAsListasAlteradas(string caso, bool esperada)
    {
        Guid origem = Guid.NewGuid();
        FaseCronograma anterior = Fase(origem, ["conta-ficticia-a", "conta-ficticia-b"], false);
        FaseCronograma atual = Fase(caso == "nova" ? Guid.NewGuid() : origem,
            caso == "ordem" ? ["conta-ficticia-b", "conta-ficticia-a"] : ["conta-ficticia-a", "conta-ficticia-b"], caso == "unidade");
        IReadOnlyCollection<FaseCronograma>? publicadas = caso == "publicacao" ? null : [anterior];
        FasesComAssinantesAConferir.Selecionar(publicadas, [atual]).Contains(atual).Should().Be(esperada);
    }

    private static FaseCronograma Fase(Guid origem, string[] codigos, bool outraUnidade)
    {
        ModeloDeFase modelo = new("FASE", 1)
        {
            OrigemId = origem,
            UnidadeResponsavel = outraUnidade
            ? new(Guid.NewGuid(), "OUTRA", "OUT", "Unidade fictícia") : UnidadesDeTeste.Ceps
        };
        return FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!, modelo.Origem(), modelo.Decisoes(), modelo.Publicacoes(), [], codigos).Value!;
    }
}
