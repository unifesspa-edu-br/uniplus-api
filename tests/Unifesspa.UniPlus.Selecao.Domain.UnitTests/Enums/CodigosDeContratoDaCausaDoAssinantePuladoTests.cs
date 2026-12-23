namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Enums;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class CodigosDeContratoDaCausaDoAssinantePuladoTests
{
    [Fact]
    public void CausaDoAssinantePulado_Valores_CodigosPublicados() =>
        Enum.GetValues<CausaDoAssinantePulado>().Select(static valor => (valor, valor.Codigo())).Should().Equal(
            (CausaDoAssinantePulado.Repetido, "REPETIDO"),
            (CausaDoAssinantePulado.NaoCadastrado, "NAO_CADASTRADO"),
            (CausaDoAssinantePulado.Inativo, "INATIVO"),
            (CausaDoAssinantePulado.SemAceiteVigente, "SEM_ACEITE_VIGENTE"),
            (CausaDoAssinantePulado.SemAutoridade, "SEM_AUTORIDADE"));
}
