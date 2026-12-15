namespace Unifesspa.UniPlus.Regras.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class CondicoesDoItemDeConferenciaTests
{
    [Fact]
    public void Ler_OmissaoVazioEAlternativas_AceitaOmissaoERecusaAListaVazia()
    {
        LeituraDasCondicoesDoItem.Ler(null, "condicoes").Valor.Should().BeNull();
        (PredicadoDnf? Valor, IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> Recusas) vazia = LeituraDasCondicoesDoItem.Ler([], "condicoes");
        vazia.Valor.Should().BeNull();
        vazia.Recusas.Should().ContainSingle().Which.Field.Should().Be("condicoes");
        (PredicadoDnf? Valor, IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> Recusas) lido = LeituraDasCondicoesDoItem.Ler([[new("DADO", "IGUAL", JsonSerializer.SerializeToElement("valor"))]], "condicoes");
        lido.Recusas.Should().BeEmpty();
        lido.Valor!.Clausulas.Should().ContainSingle();
    }

    [Fact]
    public void Assumir_MesmasPosicoes_ConservaIdentificadoresEReconstrucao()
    {
        PredicadoDnf primeiro = LeituraDasCondicoesDoItem.Ler([[new("DADO", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "um", "dois" }))]], "condicoes").Valor!;
        PredicadoDnf segundo = LeituraDasCondicoesDoItem.Ler([[new("DADO", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "novo" }))]], "condicoes").Valor!;
        List<ComparacaoDoItemDeConferencia> existentes = [.. CondicoesDoItemDeConferencia.Criar(primeiro)];
        Guid comparacao = existentes[0].Id;
        Guid valor = existentes[0].Valores.First().Id;
        CondicoesDoItemDeConferencia.Assumir(existentes, CondicoesDoItemDeConferencia.Criar(segundo));
        existentes[0].Id.Should().Be(comparacao);
        existentes[0].Valores.Single().Id.Should().Be(valor);
        CondicoesDoItemDeConferencia.Reconstruir(existentes).Clausulas[0].Condicoes[0].Valor[0].GetString().Should().Be("novo");
    }

    [Fact]
    public void ConferirPartes_OperadorInvalidoEDadoDesconhecido_ConservaIndices()
    {
        var entrada = new CondicaoPrecondicaoInput("DESCONHECIDO", "INVALIDO", JsonSerializer.SerializeToElement(1));
        RecusaDaCondicao recusa = PredicadoDnfValidador.ConferirPartes(entrada, 3, 4, new Dictionary<string, DescritorDadoCandidato>())!;
        recusa.Clausula.Should().Be(3);
        recusa.Condicao.Should().Be(4);
        recusa.NaCondicao.Field.Should().Be("dado");
    }

    [Fact]
    public void ConferirCadastro_DominioDinamico_AdiaPertencimentoMasConfereTipo()
    {
        var vocabulario = new Dictionary<string, DescritorDadoCandidato> { ["DADO"] = DescritorDadoCandidato.Criar("DADO", TipoDominioDado.CategoricoDinamico, null).Value! };
        PredicadoDnf valido = LeituraDasCondicoesDoItem.Ler([[new("DADO", "IGUAL", JsonSerializer.SerializeToElement("opcao"))]], "condicoes").Valor!;
        PredicadoDnf invalido = LeituraDasCondicoesDoItem.Ler([[new("DADO", "IGUAL", JsonSerializer.SerializeToElement(123))]], "condicoes").Valor!;
        PredicadoDnfValidador.ConferirCadastro(valido, vocabulario).Should().BeEmpty();
        PredicadoDnfValidador.ConferirCadastro(invalido, vocabulario).Should().ContainSingle().Which.NaCondicao.Field.Should().Be("valor");
    }
}
