namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Sementes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Regras.Formularios;

public sealed class VinculosDaFamiliaNaAvaliacaoTests
{
    [Theory]
    [InlineData("MENOR_SOB_GUARDA", "2015-01-29", true)]
    [InlineData("MENOR_SOB_GUARDA", "2002-01-29", false)]
    [InlineData("MENOR_SOB_TUTELA", "2015-01-29", true)]
    [InlineData("MENOR_SOB_TUTELA", "2002-01-29", false)]
    [InlineData("PESSOA_SOB_CURATELA", "2015-01-29", false)]
    [InlineData("PESSOA_SOB_CURATELA", "2002-01-29", true)]
    [InlineData("PROPRIO_CANDIDATO", "2002-01-29", true)]
    public void Avaliar_VinculoEIdade_ConfereAsOpcoes(string vinculo, string nascimento, bool permitido)
    {
        Dictionary<string, JsonElement> respostas = new() { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento) };
        Dictionary<string, JsonElement> pessoa = new()
        {
            ["PARENTESCO_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement(vinculo),
            [IdadeDoMembro.Nascimento] = JsonSerializer.SerializeToElement(nascimento),
        };
        EntradaAvaliacaoFormulario entrada = EntradaAvaliacaoFormulario.SoComRespostas(respostas) with
        {
            Referencias = new Dictionary<string, DateOnly> { [IdadeDoMembro.Maioridade] = new(2027, 1, 29), [IdadeDoMembro.Idade] = new(2027, 1, 29) },
            RespostasDosGrupos = new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> { ["COMPOSICAO_FAMILIAR"] = [new("pessoa", pessoa)] },
        };
        AvaliacaoOcorrencia avaliada = AvaliadorFormulario.Avaliar(ModelosDaSementePsrMedicina2027.Habilitacao().ParaAvaliacao([], []), entrada).Grupos.Single().Ocorrencias.Single();
        avaliada.Itens.Single(i => i.DadoCodigo == "PARENTESCO_MEMBRO_FAMILIA").RestricoesVioladas.Should().HaveCount(permitido ? 0 : 1);
    }
}
