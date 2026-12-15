namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ValoresDasCondicoesDosItensTests
{
    private const string Caminho = "/cronograma/fases/0/bancasRequeridas/0/itensDeConferencia/0/condicoes/0/0/valor";

    [Theory]
    [InlineData("INVALIDO", "1.5", "número inteiro")]
    [InlineData("INVALIDO", "[1]", "somente textos")]
    [InlineData("IGUAL", "1.5", "número inteiro")]
    [InlineData("IGUAL", "1e2", "número inteiro")]
    [InlineData("IGUAL", "9223372036854775808", "número inteiro")]
    [InlineData("IGUAL", "-9223372036854775809", "número inteiro")]
    [InlineData("ALGUM_DE", "[\"texto\", 1]", "somente textos")]
    [InlineData("NENHUM_DE", "[null]", "somente textos")]
    [InlineData("MAIOR_IGUAL", "true", "número inteiro")]
    [InlineData("MENOR_IGUAL", "\"texto\"", "número inteiro")]
    [InlineData("ALGUM_DE", "true", "valor compatível")]
    public void ValorInvalido_AcumulaComRecusaIndependente(string operador, string valor, string trechoDaMensagem)
    {
        IdentificacaoECronogramaLidos lidos = Ler(operador, valor, null);
        PartesRecusadas(lidos).Should().Contain((Caminho, "CondicaoDnf.FormaIncoerenteComOperador"));
        PartesRecusadas(lidos).Should().Contain(parte => parte.Ponteiro!.EndsWith("/chave", StringComparison.Ordinal));
        Mensagens(lidos).Should().Contain(mensagem => mensagem.Contains(trechoDaMensagem, StringComparison.Ordinal));
        lidos.Cronograma.CronogramaFases.Single().BancasRequeridas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("IGUAL", "\"texto\"", "texto", null, null)]
    [InlineData("IGUAL", "true", null, null, true)]
    [InlineData("MAIOR_IGUAL", "-9223372036854775808", null, long.MinValue, null)]
    [InlineData("MENOR_IGUAL", "9223372036854775807", null, long.MaxValue, null)]
    public void ValorEscalarValido_EhLido(string operador, string valor, string? texto, long? inteiro, bool? booleano)
    {
        IdentificacaoECronogramaLidos lidos = Ler(operador, valor, "item");
        ComparacaoDoItemDeConferencia condicao = lidos.Cronograma.ConferenciasDasBancas.Da(ChaveLocal.Criar("banca_0").Value).Itens.Single().Condicoes.Single();
        condicao.ValorTexto.Should().Be(texto);
        condicao.ValorInteiro.Should().Be(inteiro);
        condicao.ValorBooleano.Should().Be(booleano);
        PartesRecusadas(lidos).Should().BeEmpty();
    }

    private static IdentificacaoECronogramaLidos Ler(string operador, string valor, string? chave)
    {
        CondicaoSobreDadoNoDocumento comparacao = new("DADO", operador, JsonSerializer.Deserialize<JsonElement>(valor));
        ItemDeConferenciaDeclarado item = new(chave, "Verificar.") { Condicoes = [[comparacao]] };
        BancaNoDocumento banca = Banca(0, "banca_0", "ANALISE_RECURSOS", [], null) with { ItensDeConferencia = [item] };
        FaseNoDocumento fase = Fase(0, "recurso", "RECURSO") with { Bancas = [banca] };
        return IdentificacaoECronogramaLidos.Ler(new(Identificacao(), [fase]), LeituraDosItensDeConferenciaNasBancasTests.CadastrosComDados());
    }
}
