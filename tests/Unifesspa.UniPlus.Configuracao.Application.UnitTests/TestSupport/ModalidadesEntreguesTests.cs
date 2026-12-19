namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;

using System.Collections.Generic;
using System.Linq;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;

using Xunit;

public sealed class ModalidadesEntreguesTests
{
    [Fact]
    public void Todas_Semente_MaterializaCodigosRegrasEParametros()
    {
        IReadOnlyList<Modalidade> modalidades = ModalidadesEntregues.Todas();
        modalidades.Select(m => m.Codigo.Valor).Should().BeEquivalentTo(ModalidadeSeed.Itens.Select(i => i.Codigo));
        modalidades.Should().HaveCount(12);
        foreach (Modalidade modalidade in modalidades)
        {
            modalidade.RegraDeAplicabilidade.MesmoConteudo(ModalidadeSeed.Itens.Single(i => i.Codigo == modalidade.Codigo.Valor).RegraDeAplicabilidade).Should().BeTrue();
        }
        Modalidade pcd = modalidades.Single(m => m.Codigo.Valor == "AC_PCD");
        pcd.RemanejamentoParametros.Destino.Should().Be("AC");
        pcd.RemanejamentoParametros.Par.Should().BeNull();
        pcd.RemanejamentoParametros.DestinoFinal.Should().BeNull();
    }
}
