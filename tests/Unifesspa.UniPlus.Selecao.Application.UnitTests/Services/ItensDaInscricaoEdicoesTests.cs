namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ItensDaInscricaoEdicoesTests
{
    [Fact]
    public void Secoes_DuasEdicoes_MantemOrdemERotulos()
    {
        DadoDoProcesso dado = new("EDICOES_DO_ENEM", "Edições", "", FormaDoValorDoItem.Opcoes, null,
            ClassificacaoDeProtecao.Publico, null, "INSCRICAO", 1,
            new Dictionary<string, string> { ["2024"] = "ENEM 2024", ["2025"] = "ENEM 2025" }, false);
        DadosDaVersao dados = new(new Dictionary<string, DadoDoProcesso> { [dado.Codigo] = dado }, [],
            new Dictionary<string, DadoDoProcesso>(), new Dictionary<string, string>());
        Dictionary<string, JsonElement> respostas = new() { [dado.Codigo] = JsonSerializer.SerializeToElement(new[] { "2025", "2024" }) };

        IReadOnlyList<SecaoDaInscricaoDto> secoes = ItensDaInscricao.Secoes(respostas, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), dados, false, FormaDoIdentificador.Mascarado);

        JsonElement valor = secoes.Single().Itens.Single().Valor!.Value;
        valor.GetRawText().Should().Be("[{\"codigo\":\"2025\",\"rotulo\":\"ENEM 2025\"},{\"codigo\":\"2024\",\"rotulo\":\"ENEM 2024\"}]");
    }
}
