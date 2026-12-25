namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ConteudoIgualDoParecerDaClassificacaoTests
{
    private static readonly Guid Motivo = Identidade(9102);
    private static readonly ParecerDaClassificacao Parecer = Registrado("3.8", "9.2");

    [Theory(DisplayName = "O conteúdo é o mesmo com os mesmos itens, em qualquer ordem")]
    [InlineData(new[] { "3.8", "9.2" }, true)]
    [InlineData(new[] { "9.2", "3.8" }, true)]
    [InlineData(new[] { "3.8" }, false)]
    [InlineData(new[] { "3.8", "9.2", "10" }, false)]
    [InlineData(new string[0], false)]
    public void TemOMesmoSentidoMotivoEItens_CadaConjuntoDeItens_ComparaSemAOrdem(string[] itens, bool esperado) =>
        Parecer.TemOMesmoSentidoMotivoEItens(SentidoDoMotivo.Desfavoravel, Motivo, Itens(itens)).Should().Be(esperado);

    [Fact(DisplayName = "Outro motivo ou outro sentido é outro conteúdo")]
    public void TemOMesmoSentidoMotivoEItens_OutroMotivoOuSentido_Falso()
    {
        Parecer.TemOMesmoSentidoMotivoEItens(SentidoDoMotivo.Desfavoravel, Identidade(9103), Itens("3.8", "9.2")).Should().BeFalse();
        Parecer.TemOMesmoSentidoMotivoEItens(SentidoDoMotivo.Favoravel, Motivo, Itens("3.8", "9.2")).Should().BeFalse();
    }

    private static ItensDoEditalDescumpridos Itens(params string[] itens) => ItensDoEditalDescumpridos.Criar(itens, "itensDescumpridos").Value!;

    private static ParecerDaClassificacao Registrado(params string[] itens)
    {
        CalculoDaClassificacao calculo = Registrar(Concluida());
        return ParecerDaClassificacao.Registrar(calculo, calculo.Situacao(SemEdicaoValida), Identidade(9101),
            new(Motivo, Itens(itens), null), new("conta-da-banca", "Avaliador de Teste", Instante), null);
    }
}
