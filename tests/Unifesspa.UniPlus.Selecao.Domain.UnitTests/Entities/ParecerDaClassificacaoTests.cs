namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class ParecerDaClassificacaoTests
{
    private static readonly Guid Banca = Identidade(9101);
    private static readonly Guid Motivo = Identidade(9102);
    private static readonly Guid Anterior = Identidade(9103);
    private static readonly AutoriaDoRegistro Autoria = new("conta-da-banca", "Avaliador de Teste", Instante);
    private static readonly TextoSensivelCifrado Texto = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private static readonly ConteudoDoParecerDaClassificacao SoOMotivo = new(Motivo, ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, null);
    private static readonly CalculoDaClassificacao Calculo = ApoioDoCalculoDaClassificacao.Registrar(Concluida());

    [Theory(DisplayName = "Só o parecer desfavorável admite texto complementar e itens do edital")]
    [InlineData(SentidoDoMotivo.Favoravel, false)]
    [InlineData(SentidoDoMotivo.Desfavoravel, true)]
    public void AdmiteTextoEItens_CadaSentido_SoODesfavoravel(SentidoDoMotivo sentido, bool esperado) =>
        ParecerDaClassificacao.AdmiteTextoEItens(sentido).Should().Be(esperado);

    [Fact(DisplayName = "O parecer desfavorável guarda o cálculo conferido, o sentido que saiu dele, a autoria, o texto e os itens na ordem")]
    public void Registrar_Desfavoravel_GuardaTudo()
    {
        ParecerDaClassificacao parecer = Registrar(SemEdicaoValida, new(Motivo, ItensDoEditalDescumpridos.Criar(["9.2", "3.8"], "itensDescumpridos").Value!, Texto), Anterior);

        parecer.Id.Should().NotBeEmpty();
        (parecer.ProcessoSeletivoId, parecer.VersaoConfiguracaoId, parecer.BancaId).Should().Be((Processo, Versao, Banca));
        (parecer.CalculoId, parecer.ItemDoEdital, parecer.CicloDoItem).Should().Be((Calculo.Id, "resultado-preliminar", 2));
        (parecer.InscricaoId, parecer.Sentido, parecer.MotivoId).Should().Be((Identidade(SemEdicaoValida), SentidoDoMotivo.Desfavoravel, Motivo));
        parecer.TextoComplementar.Should().BeSameAs(Texto);
        (parecer.DecididoPorConta, parecer.DecididoPorNome, parecer.DecididoEm).Should().Be(("conta-da-banca", "Avaliador de Teste", Instante));
        parecer.SubstituiId.Should().Be(Anterior);
        parecer.ItensDescumpridos.Select(static item => (item.ParecerId, item.Ordem, item.Item)).Should().Equal((parecer.Id, 1, "9.2"), (parecer.Id, 2, "3.8"));
    }

    [Fact(DisplayName = "O parecer desfavorável só com o motivo é aceito: os itens e o texto são opcionais")]
    public void Registrar_DesfavoravelSoComOMotivo_Aceita()
    {
        ParecerDaClassificacao parecer = Registrar(SemEdicaoValida, SoOMotivo);

        parecer.Sentido.Should().Be(SentidoDoMotivo.Desfavoravel);
        parecer.ItensDescumpridos.Should().BeEmpty();
        (parecer.TextoComplementar, parecer.SubstituiId).Should().Be((null, null));
    }

    [Fact(DisplayName = "Quem tem uma edição eliminada e outra válida recebe parecer favorável")]
    public void Registrar_ComEdicaoValida_Favoravel() => Registrar(Fernanda, SoOMotivo).Sentido.Should().Be(SentidoDoMotivo.Favoravel);

    [Fact(DisplayName = "O parecer favorável com texto ou com itens não é registrado")]
    public void Registrar_FavoravelComTextoOuItens_LancaExcecao()
    {
        FluentActions.Invoking(() => Registrar(Fernanda, new(Motivo, ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, Texto))).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => Registrar(Fernanda, new(Motivo, ItensDoEditalDescumpridos.Criar(["3.8"], "itensDescumpridos").Value!, null))).Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "A situação da pessoa em outro cálculo não serve ao parecer")]
    public void Registrar_SituacaoDeOutroCalculo_LancaExcecao()
    {
        SituacaoDaPessoaNoCalculo deOutro = ApoioDoCalculoDaClassificacao.Registrar(Concluida(), numero: 2).Situacao(Fernanda);

        FluentActions.Invoking(() => ParecerDaClassificacao.Registrar(Calculo, deOutro, Banca, SoOMotivo, Autoria, null)).Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Sem banca, motivo ou instante, ou com o parecer substituído vazio, não há registro")]
    public void Registrar_SemDadoObrigatorio_LancaExcecao()
    {
        SituacaoDaPessoaNoCalculo pessoa = Calculo.Situacao(Fernanda);
        Func<object>[] tentativas =
        [
            () => ParecerDaClassificacao.Registrar(Calculo, pessoa, Guid.Empty, SoOMotivo, Autoria, null),
            () => ParecerDaClassificacao.Registrar(Calculo, pessoa, Banca, SoOMotivo, Autoria, Guid.Empty),
            () => ParecerDaClassificacao.Registrar(Calculo, pessoa, Banca, SoOMotivo, new("conta-da-banca", null, default), null),
            () => new ConteudoDoParecerDaClassificacao(Guid.Empty, ItensDoEditalDescumpridos.Criar(null, "itensDescumpridos").Value!, null),
        ];

        foreach (Func<object> tentativa in tentativas)
            tentativa.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact(DisplayName = "O texto do parecer e das partes dele não traz nada do conteúdo")]
    public void ToString_ParecerEPartes_SoOTipo()
    {
        ConteudoDoParecerDaClassificacao conteudo = new(Motivo, ItensDoEditalDescumpridos.Criar(["3.8"], "itensDescumpridos").Value!, Texto);
        ParecerDaClassificacao parecer = Registrar(SemEdicaoValida, conteudo);

        foreach (object parte in new object[] { parecer, parecer.ItensDescumpridos.Single(), conteudo, conteudo.ItensDescumpridos, Calculo.Situacao(Fernanda) })
            parte.GetType().FullName.Should().EndWith(parte.ToString());
    }

    private static ParecerDaClassificacao Registrar(int pessoa, ConteudoDoParecerDaClassificacao conteudo, Guid? substituiId = null) =>
        ParecerDaClassificacao.Registrar(Calculo, Calculo.Situacao(pessoa), Banca, conteudo, Autoria, substituiId);
}
