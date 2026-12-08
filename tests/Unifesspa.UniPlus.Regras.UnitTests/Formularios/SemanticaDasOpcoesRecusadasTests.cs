namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class SemanticaDasOpcoesRecusadasTests
{
    [Fact]
    public void Semantica_GrupoSemValoresEOutroForaDoDominio_ConferePartesAceitas()
    {
        CondicaoPrecondicaoInput condicao = new("ALVO", "IGUAL", JsonSerializer.SerializeToElement("X"));
        RestricaoValorInput entrada = new("OPCOES_PERMITIDAS", Entradas: [new([], [[condicao]]), new(["X"])]);
        RegrasLidasDoCampo regras = new(null, null, [null], null)
        {
            GruposDasOpcoesRecusadas = EntradaDeRegras.GruposDeOpcoesLidos(entrada, 0),
        };
        IEnumerable<Unifesspa.UniPlus.Kernel.Results.FieldError> recusas = ConferenciaNoCatalogo.SemanticaDasRestricoes(Alvo(), TipoDeCampo.EscolhaUnica, regras,
            new Dictionary<string, DadoDoCatalogo>(), Vocabulario(), new Dictionary<string, DominioDeValores>());

        recusas.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("restricoes[0].entradas[0].quando[0][0].valor", PredicadoDnfErrorCodes.ValorForaDoDominio),
            ("restricoes[0].entradas[1].valores", PredicadoDnfErrorCodes.ValorForaDoDominio));
    }
    private static DadoDoCatalogo Alvo() => new("ALVO", "Alvo", TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico,
        OrigemDado.Declarado, "CAMPO_FORMULARIO:ALVO", FonteValoresDado.Catalogo, EscopoDado.Candidato,
        true, [new("A", "Opção A", true)], ProtecaoAprovada: true);

    private static Dictionary<string, DescritorDadoCandidato> Vocabulario() => new(StringComparer.Ordinal)
    { ["ALVO"] = DescritorDadoCandidato.Criar("ALVO", TipoDominioDado.CategoricoEstatico, ["A"]).Value! };

}
