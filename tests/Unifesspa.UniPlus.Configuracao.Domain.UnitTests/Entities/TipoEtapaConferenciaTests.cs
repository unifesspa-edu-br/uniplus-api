namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;

public sealed class TipoEtapaConferenciaTests
{
    [Fact]
    public void Criar_ApenasConferencia_AdmiteTipo()
    {
        Result<TipoEtapa> resultado = TipoEtapa.Criar("CONFERENCIA", "Conferência", null, false, false, false, true);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.AdmiteConferencia.Should().BeTrue();
    }

    [Fact]
    public void Atualizar_ConferenciaOmitida_RemoveSinalizador()
    {
        TipoEtapa tipo = TipoEtapa.Criar("TIPO", "Tipo", null, true, false, false, true).Value!;
        Result resultado = tipo.Atualizar("Tipo", null, true, false, false);
        resultado.IsSuccess.Should().BeTrue();
        tipo.AdmiteConferencia.Should().BeFalse();
    }
}
