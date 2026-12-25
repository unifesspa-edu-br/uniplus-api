namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoParecerDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class PedidoDoParecerTests
{
    private static readonly Guid Motivo = Identidade(9102);

    // Helena não tem resultado no INEP, Marlene e Leandro faltaram, e Fernanda faltou numa edição e tem outra válida.
    private static readonly CalculoDaClassificacao Calculo = CalculoComDuasOpcoes([Falta],
        Pessoa(Helena, SemResultado()).Escolhendo(CursoA), Pessoa(Marlene, FaltandoARedacao()).Escolhendo(CursoA),
        Pessoa(Leandro, FaltandoARedacao()).Escolhendo(CursoB), Pessoa(Fernanda, FaltandoARedacao(2024), ComNota(700m)).Escolhendo(CursoA));

    [Fact(DisplayName = "O pedido só com a inscrição e o motivo não tem recusa, e o sentido desfavorável aceita a falta de itens")]
    public void Recusas_SoInscricaoEMotivo_Nenhuma()
    {
        PedidoDoParecer pedido = Pedido();

        pedido.RecusasDaDeclaracao().Should().BeEmpty();
        pedido.RecusasDoSentido(SentidoDoMotivo.Desfavoravel).Should().BeEmpty();
        pedido.RecusasDoSentido(SentidoDoMotivo.Favoravel).Should().BeEmpty();
    }

    [Fact(DisplayName = "Todas as recusas do que foi informado saem juntas: inscrições, texto, itens e motivo, nesta ordem")]
    public void RecusasDaDeclaracao_TodosOsDefeitos_SequenciaCompleta()
    {
        Guid[] inscricoes = [.. Enumerable.Range(1, 1000).Select(Identidade), Identidade(1), Identidade(2)];

        new PedidoDoParecer(inscricoes, Guid.Empty, ["3.8", " ", "3.8", new string('9', 21), "9\n2"], " ").RecusasDaDeclaracao()
            .Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
                ("inscricaoIds", ParecerDaInscricaoErrorCodes.LoteAcimaDoLimite),
                ("inscricaoIds[1000]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas),
                ("inscricaoIds[1001]", ParecerDaInscricaoErrorCodes.InscricoesRepetidas),
                ("textoComplementar", ParecerDaInscricaoErrorCodes.TextoInvalido),
                ("itensDescumpridos[1]", CodigosDeValidacao.Obrigatorio),
                ("itensDescumpridos[2]", ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
                ("itensDescumpridos[3]", CodigosDeValidacao.Tamanho),
                ("itensDescumpridos[4]", CodigosDeValidacao.Formato),
                ("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoInformado));
    }

    [Fact(DisplayName = "O pedido sem nada informado recusa as inscrições e o motivo, porque o texto e os itens são opcionais")]
    public void RecusasDaDeclaracao_NadaInformado_InscricoesEMotivo() =>
        new PedidoDoParecer(null, Guid.Empty, null, null).RecusasDaDeclaracao().Should().Equal(
            Recusa("inscricaoIds", ParecerDaInscricaoErrorCodes.SemInscricoes, "Informe ao menos uma inscrição."),
            Recusa("motivoId", ParecerDaInscricaoErrorCodes.MotivoNaoInformado, "Informe o motivo do parecer."));

    [Fact(DisplayName = "O motivo favorável recusa os itens e o texto, juntos")]
    public void RecusasDoSentido_FavoravelComItensETexto_RecusaOsDois() =>
        Pedido(["3.8"], "texto").RecusasDoSentido(SentidoDoMotivo.Favoravel).Should().Equal(
            Recusa("itensDescumpridos", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos, "Retire os itens do edital: eles não são admitidos no resultado favorável."),
            Recusa("textoComplementar", ParecerDaInscricaoErrorCodes.TextoNaoAdmitidoNoDeferimento, "O texto complementar não é admitido no parecer favorável."));

    [Fact(DisplayName = "O motivo desfavorável aceita os itens e o texto")]
    public void RecusasDoSentido_DesfavoravelComItensETexto_Nenhuma() =>
        Pedido(["3.8"], "texto").RecusasDoSentido(SentidoDoMotivo.Desfavoravel).Should().BeEmpty();

    [Fact(DisplayName = "Pessoas eliminadas por causas diferentes no mesmo pedido dão uma só recusa, na lista de inscrições e sem posição")]
    public void RecusaDasCausas_CausasDiferentes_UmaRecusa() =>
        RecusaDasCausas(Helena, Marlene, Leandro).Should().Be(Recusa("inscricaoIds", ParecerDaClassificacaoErrorCodes.CausasDiferentes,
            "Num mesmo pedido, as pessoas eliminadas precisam ter as mesmas causas."));

    [Fact(DisplayName = "Ter só parte das causas da outra pessoa também é ter causas diferentes, em qualquer ordem")]
    public void RecusaDasCausas_CausasContidas_Recusa()
    {
        CalculoDaClassificacao calculo = CalculoComDuasOpcoes([Falta],
            Pessoa(Helena, SemResultado()).Escolhendo(CursoA), Pessoa(Marlene, SemResultado(2024), FaltandoARedacao()).Escolhendo(CursoA));
        PedidoDoParecer pedido = new([Identidade(Helena), Identidade(Marlene)], Motivo, null, null);

        pedido.RecusaDasCausas(calculo).Should().NotBeNull();
        new PedidoDoParecer([Identidade(Marlene), Identidade(Helena)], Motivo, null, null).RecusaDasCausas(calculo).Should().NotBeNull();
    }

    [Fact(DisplayName = "As mesmas causas, mesmo em cursos diferentes, são aceitas no mesmo pedido")]
    public void RecusaDasCausas_MesmasCausas_Nula() => RecusaDasCausas(Marlene, Leandro).Should().BeNull();

    [Fact(DisplayName = "As causas de quem tem resultado favorável não são comparadas")]
    public void RecusaDasCausas_FavoravelComCausa_NaoCompara() => RecusaDasCausas(Helena, Fernanda).Should().BeNull();

    [Fact(DisplayName = "Quem não está no pedido não entra na comparação das causas")]
    public void RecusaDasCausas_PessoaForaDoPedido_NaoCompara() => RecusaDasCausas(Helena).Should().BeNull();

    [Fact(DisplayName = "A inscrição que não está no cálculo não entra na comparação, e as outras continuam comparadas")]
    public void RecusaDasCausas_InscricaoForaDoCalculo_ComparaAsDemais()
    {
        new PedidoDoParecer([Guid.CreateVersion7(), Identidade(Helena)], Motivo, null, null).RecusaDasCausas(Calculo).Should().BeNull();
        new PedidoDoParecer([Guid.CreateVersion7(), Identidade(Helena), Identidade(Marlene)], Motivo, null, null)
            .RecusaDasCausas(Calculo).Should().NotBeNull();
    }

    [Fact(DisplayName = "As listas do pedido não podem ser alteradas depois de conferidas")]
    public void Construtor_Listas_SomenteLeitura()
    {
        PedidoDoParecer pedido = Pedido(["3.8"]);

        FluentActions.Invoking(() => ((IList<Guid>)pedido.Inscricoes.Ids)[0] = Guid.CreateVersion7()).Should().Throw<NotSupportedException>();
        FluentActions.Invoking(() => ((IList<string?>)pedido.ItensDescumpridos)[0] = "9.2").Should().Throw<NotSupportedException>();
    }

    [Fact(DisplayName = "O texto do pedido não traz o que a banca digitou")]
    public void ToString_Pedido_SoOTipo() => Pedido(["3.8"], "texto").ToString().Should().Be(nameof(PedidoDoParecer));

    private static PedidoDoParecer Pedido(string[]? itens = null, string? texto = null) => new([Identidade(Helena)], Motivo, itens, texto);

    private static FieldError? RecusaDasCausas(params int[] pessoas) =>
        new PedidoDoParecer([.. pessoas.Select(Identidade)], Motivo, null, null).RecusaDasCausas(Calculo);

    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
