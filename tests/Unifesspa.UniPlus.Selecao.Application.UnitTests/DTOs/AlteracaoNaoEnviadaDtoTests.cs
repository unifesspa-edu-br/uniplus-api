namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.DTOs;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

public sealed class AlteracaoNaoEnviadaDtoTests
{
    [Fact]
    public void Serializar_AlteracaoComPrazo_UsaNomesDoContrato()
    {
        DateTimeOffset fim = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        InscricaoDto inscricao = ExemplosDoContratoDeInscricao.Inscricao with
        {
            AlteracaoNaoEnviada = new AlteracaoNaoEnviadaDto(["FORMULARIO"]),
            PrazoDaCorrecao = new PrazoDaCorrecaoDto(fim, FusoHorarioDto.Institucional, false),
        };
        using JsonDocument json = JsonDocument.Parse(JsonSerializer.Serialize(inscricao, JsonSerializerOptions.Web));
        JsonElement alteracao = json.RootElement.GetProperty("alteracaoNaoEnviada");
        alteracao.GetProperty("formulariosComArquivoAlterado")[0].GetString().Should().Be("FORMULARIO");
        alteracao.EnumerateObject().Should().ContainSingle();
        JsonElement prazo = json.RootElement.GetProperty("prazoDaCorrecao");
        prazo.GetProperty("fim").GetDateTimeOffset().Should().Be(fim);
        prazo.GetProperty("fusoHorario").GetProperty("id").GetString().Should().Be("America/Belem");
        prazo.GetProperty("aberto").GetBoolean().Should().BeFalse();
    }
}
