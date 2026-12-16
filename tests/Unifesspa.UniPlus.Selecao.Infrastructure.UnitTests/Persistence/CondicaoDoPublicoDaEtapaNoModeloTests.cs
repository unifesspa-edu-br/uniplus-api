namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class CondicaoDoPublicoDaEtapaNoModeloTests
{
    [Fact]
    public void Modelo_CondicaoDoPublico_MapeiaJsonAnulavelInterno()
    {
        IProperty propriedade = ModeloDaSelecao.Propriedade(typeof(EtapaProcesso), nameof(EtapaProcesso.CondicaoDoPublico));
        propriedade.GetColumnName().Should().Be("condicao_do_publico");
        propriedade.GetColumnType().Should().Be("jsonb");
        propriedade.IsNullable.Should().BeTrue();
        propriedade.GetValueConverter().Should().NotBeNull();
        propriedade.GetValueComparer().Should().NotBeNull();
        ClassificacaoDeProtecaoNoModelo.Resolver(propriedade).Should().Be(ClassificacaoDeProtecao.Interno);
    }
}
