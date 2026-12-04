namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ConferenciaNaCriacaoDoTermoTests
{
    [Fact]
    public void Criar_TextoInvalido_NaoConfereFormato()
    {
        var conferencia = new ConferenciaSubstituta();

        Result<ConteudoDoTermo> resultado = ConteudoDoTermo.Criar("curto", "", true, conferencia);

        conferencia.TextoRecebido.Should().BeNull();
        resultado.Errors.Select(e => e.Field).Should().Equal("texto", "ato");
    }

    [Fact]
    public void Criar_FormatoEAtoInvalidos_AcumulaRecusasComLinha()
    {
        var conferencia = new ConferenciaSubstituta();
        string texto = TermosDeTeste.Texto();

        Result<ConteudoDoTermo> resultado = ConteudoDoTermo.Criar($"  {texto}  ", "", true, conferencia);

        conferencia.TextoRecebido.Should().Be(texto);
        resultado.Errors.Select(e => e.Field).Should().Equal("texto", "texto", "ato");
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(TermoErrorCodes.TextoInvalido, TermoErrorCodes.TextoInvalido, TermoErrorCodes.AtoInvalido);
        resultado.Errors[0].Error.Message.Should().Be("Linha 2: Imagem não é aceita.");
        resultado.Errors[1].Error.Message.Should().Be("Linha 4: HTML escrito no texto não é aceito.");
        resultado.Errors[0].Posicao.Should().Be(new PosicaoNoArquivo(2, null));
        resultado.Errors[1].Posicao.Should().Be(new PosicaoNoArquivo(4, null));
    }

    private sealed class ConferenciaSubstituta : IConferenciaDoTextoFormatado
    {
        public string? TextoRecebido { get; private set; }

        public IReadOnlyList<RecusaDoTextoFormatado> Conferir(string textoNormalizado)
        {
            TextoRecebido = textoNormalizado;
            return [new(2, MotivoDaRecusaDoTextoFormatado.Imagem), new(4, MotivoDaRecusaDoTextoFormatado.HtmlNoTexto)];
        }
    }
}
