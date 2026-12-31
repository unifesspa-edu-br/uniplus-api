namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ConvitesNoModeloTests
{
    [Theory]
    [InlineData("entrevista")]
    [InlineData("discussao")]
    public void Convites_Coluna_UsaCodigoObrigatorioEClassificacaoInterna(string sala)
    {
        IProperty propriedade = ModeloDaSelecao.PropriedadeDaColuna("sessoes_da_banca", $"{sala}_convites");
        propriedade.IsNullable.Should().BeFalse();
        propriedade.GetMaxLength().Should().Be(32);
        propriedade.GetComment().Should().NotBeNullOrWhiteSpace();
        ClassificacaoDeProtecaoNoModelo.Resolver(propriedade).Should().Be(ClassificacaoDeProtecao.Interno);
        ModeloDaSelecao.SqlDaRestricao(typeof(SessaoAgendada), $"ck_sessoes_da_banca_{sala}_convites")
            .Should().Contain("'POR_ENVIAR'").And.Contain("'ENVIADOS'").And.Contain("'ENVIADOS_SEM_TODA_A_BANCA'").And.Contain("'NAO_ENVIADOS'");
    }
}
