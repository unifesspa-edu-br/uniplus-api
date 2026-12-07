namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ConferenciaDaRegraDeAplicabilidadeCondicoesTests
{
    [Fact]
    public void Conferir_CondicoesDesconhecidasEmClausulasDiferentes_RecusaCadaCondicao()
    {
        CondicaoDnf primeira = CondicaoDnf.Criar("DESCONHECIDO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        CondicaoDnf segunda = CondicaoDnf.Criar("OUTRO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        CondicaoDnf valida = CondicaoDnf.Criar("DADO", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        PredicadoDnf regra = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, primeira), (1, valida), (1, segunda)]).Value!;
        IReadOnlyList<FieldError> erros = ConferenciaDaRegraDeAplicabilidade.Conferir(regra, null, new CatalogoDeDados([DadoDeTesteDaAlteracao.Declarado("DADO")], []));
        erros.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("regraDeAplicabilidade[0][0].dado", "PredicadoDnf.DadoDesconhecido"),
            ("regraDeAplicabilidade[1][1].dado", "PredicadoDnf.DadoDesconhecido"));
    }
}
