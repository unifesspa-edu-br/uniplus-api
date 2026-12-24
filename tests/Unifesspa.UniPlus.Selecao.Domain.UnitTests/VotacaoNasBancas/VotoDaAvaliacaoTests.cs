namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static AvaliacaoEmVotacaoDeTeste;

public sealed class VotoDaAvaliacaoTests
{
    private readonly AvaliacaoEmVotacaoDeTeste _teste = new();

    private RegistroDeVotoNovo Registro(SentidoDoMotivo? sentido) => new(
        new(_teste.Integrante.Id, _teste.Integrante.Id, FuncaoNaBanca.Integrante), 1, sentido, _teste.Integrante.Pessoa,
        BancaDeTeste.Dia(2));

    [Theory]
    [InlineData(SentidoDoMotivo.Desfavoravel)]
    [InlineData(null)]
    public void Criar_ComVotoQueNaoEODoRegistro_Recusa(SentidoDoMotivo? sentidoDoRegistro)
    {
        VotoPreparado favoravel = Preparado(Informado().EmClaro(Chaves));

        FluentActions.Invoking(() => VotoDaAvaliacao.Criar(_teste.Id, 1, 1, Registro(sentidoDoRegistro), favoravel))
            .Should().Throw<ArgumentException>().WithParameterName("voto");
    }

    [Fact]
    public void Criar_VotoSemComprovanteLido_Recusa()
    {
        VotoPreparado semLeitura = Preparado(Informado(lidos: []).EmClaro(Chaves));

        FluentActions.Invoking(() => VotoDaAvaliacao.Criar(_teste.Id, 1, 1, Registro(SentidoDoMotivo.Favoravel), semLeitura))
            .Should().Throw<ArgumentException>().WithParameterName("voto");
    }

    [Fact]
    public void Restaurar_ComConteudoDeOutroRegistro_Recusa()
    {
        VotoDaAvaliacao voto = _teste.Votar(_teste.Integrante).Value!.Voto;
        VotoEmClaro outro = Informado().EmClaro(Chaves);

        FluentActions.Invoking(() => voto.Restaurar(outro.Conteudo, outro.Marcacoes)).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void LerEmClaro_DeQuemDeixouOLugar_Lanca()
    {
        VotoDaAvaliacao deixado = VotoDaAvaliacao.Criar(_teste.Id, 1, 1, Registro(null), voto: null);

        FluentActions.Invoking(deixado.LerEmClaro).Should().Throw<InvalidOperationException>();
        deixado.Sentido.Should().BeNull();
    }
}
