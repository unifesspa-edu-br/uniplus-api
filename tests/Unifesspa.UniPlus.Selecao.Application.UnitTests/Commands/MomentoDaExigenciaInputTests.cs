namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

public sealed class MomentoDaExigenciaInputTests
{
    [Fact(DisplayName = "O momento sem a etapa é aceito e vale para a fase inteira")]
    public void SemEtapa_EtapaFicaNula()
    {
        Guid faseId = Guid.CreateVersion7();

        MomentoDaExigenciaInput? momento = JsonSerializer.Deserialize<MomentoDaExigenciaInput>(
            $$"""{"faseId":"{{faseId}}","formularioCodigo":"INSCRICAO"}""", JsonSerializerOptions.Web);

        momento.Should().BeEquivalentTo(new MomentoDaExigenciaInput(faseId, null, "INSCRICAO"));
        momento!.EtapaId.Should().BeNull();
    }
}
