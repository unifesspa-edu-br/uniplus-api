namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class ModeloDeDocumentoNoModeloTests
{
    [Fact]
    public void RestricaoDaSituacao_ModeloDeDocumento_PermitePendenteEConfirmado() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(ModeloDeDocumento), "ck_modelos_de_documento_situacao")
            .Should().Be("situacao IN ('PENDENTE', 'CONFIRMADO')");
}
