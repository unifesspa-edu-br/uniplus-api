namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Wolverine.Attributes;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// Fora das consultas, só dispensa a transação quem espera outro sistema: a transação aberta antes da espera seguraria uma
/// conexão do banco. Outro uso precisa ser conferido antes de entrar aqui.
/// </summary>
public sealed class OperacoesSemTransacaoTests
{
    [Fact(DisplayName = "Fora das consultas, só a verificação do vínculo e a entrega de e-mail dispensam a transação")]
    public void ForaDasConsultas_SoQuemEsperaOutroSistemaDispensaATransacao()
    {
        IArchRule regra = MethodMembers().That().HaveAnyAttributes(typeof(NonTransactionalAttribute))
            .And().AreNotDeclaredIn(Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\..+\.Queries(\.|$)"))
            .Should().BeDeclaredIn(typeof(VerificarVinculoNaConvocacaoCommandHandler)).OrShould().BeDeclaredIn(typeof(EntregaDeEmail))
            .Because("as demais operações gravam e precisam da transação aberta para elas");

        regra.Check(ArquiteturaDasTravas.Produto);
    }
}
