namespace Unifesspa.UniPlus.Contratos.UnitTests.SolutionRules;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Amarra as duas listas de códigos de modalidade legal que a solução mantém: o catálogo
/// entregue pelo sistema em Configuração (<see cref="CodigoModalidade.CodigosLegaisFixos"/>), e o conjunto exigido em Seleção
/// (<see cref="ModalidadesFederaisLei12711"/>), que a distribuição de vagas obriga quando
/// o edital aplica a Lei 12.711/2012.
/// </summary>
/// <remarks>
/// As duas listas existem separadas de propósito: Configuração é o catálogo e Seleção é a
/// consumidora, e um módulo não referencia o domínio do outro. A cópia é aceitável porque
/// a lei é o contrato comum — mas só enquanto não divergirem. Um código renomeado de um
/// lado e não do outro produziria um edital que exige uma modalidade que o catálogo não
/// tem, e o erro só apareceria na hora de publicar.
/// </remarks>
public sealed class CatalogoLegalDeModalidadesTests
{
    [Fact(DisplayName = "Todo código exigido pela distribuição da Lei 12.711 está no catálogo entregue pelo sistema")]
    public void CodigosDeSelecao_SaoSubconjuntoDoCatalogoEntreguePeloSistema() =>
        ModalidadesFederaisLei12711.CodigosComAc.Should().BeSubsetOf(
            CodigoModalidade.CodigosLegaisFixos,
            "um código exigido pela distribuição precisa ser entregue pelo sistema "
            + "para permitir configurar a lei");

    [Fact(DisplayName = "O catálogo entregue pelo sistema acrescenta as três ações afirmativas institucionais")]
    public void CatalogoEntreguePeloSistema_ExcedeSelecaoNasModalidadesInstitucionais()
    {
        string[] exclusivosDoCatalogo = [.. CodigoModalidade.CodigosLegaisFixos
            .Except(ModalidadesFederaisLei12711.CodigosComAc, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

        exclusivosDoCatalogo.Should().Equal(
            [CodigoModalidade.AcI, CodigoModalidade.AcPcd, CodigoModalidade.AcQ],
            "nenhuma das três integra as oito modalidades federais — AC_PCD retira vaga da ampla "
            + "concorrência, AC_I e AC_Q somam ao total do curso —, mas todas são ação afirmativa "
            + "fixada por norma institucional, e as três são entregues pelo sistema");
    }
}
