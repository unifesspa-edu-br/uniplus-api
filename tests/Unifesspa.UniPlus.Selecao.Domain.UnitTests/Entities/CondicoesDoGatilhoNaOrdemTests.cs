namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// As condições do gatilho de uma exigência saem na ordem em que o autor as declarou: pela alternativa e pela posição
/// dentro dela, e nunca pela ordem em que as linhas foram inseridas ou lidas.
/// </summary>
public sealed class CondicoesDoGatilhoNaOrdemTests
{
    private static CondicaoGatilho Condicao(int alternativa, string dado) =>
        CondicaoGatilho.Criar(alternativa, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;

    private static DocumentoExigido ExigenciaCom(params CondicaoGatilho[] condicoes) =>
        DocumentoExigido.Reidratar(
            ChaveLocal.Criar("exigencia_teste").Value,
            Guid.Parse("0190a1b2-0000-7000-8000-000000000001"),
            new DocumentoExigidoDeclarado(
                new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "LAUDO", "Laudo médico", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao),
                new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, condicoes),
                new IndeferimentoDoDocumento(true, null, []),
                new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null),
                null));

    [Fact(DisplayName = "A exigência numera as condições dentro de cada alternativa pela ordem declarada")]
    public void Vincular_NumeraAsCondicoesDeCadaAlternativa()
    {
        CondicaoGatilho a0 = Condicao(0, "A");
        CondicaoGatilho b0 = Condicao(0, "B");
        CondicaoGatilho c1 = Condicao(1, "C");
        CondicaoGatilho d0 = Condicao(0, "D");

        ExigenciaCom(a0, c1, b0, d0);

        (a0.Posicao, b0.Posicao, d0.Posicao).Should().Be((0, 1, 2));
        c1.Posicao.Should().Be(0);
    }

    [Fact(DisplayName = "A exigência devolve as condições por alternativa e posição, qualquer que seja a ordem de inserção")]
    public void Condicoes_VoltamPorAlternativaEPosicao()
    {
        DocumentoExigido exigencia = ExigenciaCom(Condicao(1, "C"), Condicao(0, "A"), Condicao(1, "D"), Condicao(0, "B"));

        exigencia.Condicoes.Select(static c => c.Dado).Should().Equal("A", "B", "C", "D");
    }

    [Fact(DisplayName = "A ordem da configuração ordena as condições pela posição, e não pela ordem recebida")]
    public void OrdemDaConfiguracao_OrdenaPelaPosicao()
    {
        DocumentoExigido primeira = ExigenciaCom(Condicao(0, "X"), Condicao(0, "Y"));
        CondicaoGatilho[] invertidas = [.. primeira.Condicoes.Reverse()];

        OrdemDaConfiguracao.CondicoesDoGatilho(invertidas).Select(static c => c.Dado).Should().Equal("X", "Y");
    }
}
