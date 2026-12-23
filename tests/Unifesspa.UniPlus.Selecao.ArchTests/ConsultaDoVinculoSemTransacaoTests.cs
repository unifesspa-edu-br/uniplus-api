namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Registro;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Wolverine.Attributes;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// A consulta do vínculo espera o sistema acadêmico. Ela tem um caminho só, e o comando que a usa não abre transação antes dela,
/// para não segurar conexão do banco durante a espera.
/// </summary>
public sealed class ConsultaDoVinculoSemTransacaoTests
{
    [Fact(DisplayName = "Na aplicação, só o serviço da consulta por chamada usa a porta do sistema acadêmico")]
    public void Aplicacao_UmCaminhoSoAteOSistemaAcademico()
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.Application(\.|$)")
            .And().AreNot(typeof(ConsultaDoVinculoPorChamada))
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(IConsultaDoVinculoAtivo).FullName!)
            .Because("a resposta precisa ser guardada para a chamada, e só esse serviço a guarda");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    [Fact(DisplayName = "Entre os comandos da Seleção, só o que verifica o vínculo dispensa a transação")]
    public void Comandos_SoAVerificacaoDispensaATransacao()
    {
        IArchRule regra = MethodMembers().That().HaveAnyAttributes(typeof(NonTransactionalAttribute))
            .And().AreDeclaredIn(Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.Application\.Commands(\.|$)"))
            .Should().BeDeclaredIn(typeof(VerificarVinculoNaConvocacaoCommandHandler))
            .Because("os demais comandos gravam e precisam da transação aberta para eles");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    [Fact(DisplayName = "O comando que verifica o vínculo dispensa a transação")]
    public void Verificacao_DispensaATransacao()
    {
        IArchRule regra = MethodMembers().That().AreDeclaredIn(typeof(VerificarVinculoNaConvocacaoCommandHandler))
            .And().HaveNameStartingWith("Handle(")
            .Should().HaveAnyAttributes(typeof(NonTransactionalAttribute))
            .Because("a transação aberta antes da consulta seguraria uma conexão do banco por pessoa durante a espera");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    [Fact(DisplayName = "Na aplicação, só a verificação pedida pela pessoa convocada chega à consulta por chamada")]
    public void Aplicacao_SoAVerificacaoChegaAConsulta()
    {
        SoQuemPodeUsa(typeof(ConsultaDoVinculoPorChamada), typeof(VerificacaoDoVinculoNaConvocacao));
        SoQuemPodeUsa(typeof(VerificacaoDoVinculoNaConvocacao), typeof(VerificarVinculoNaConvocacaoCommandHandler));
    }

    private static void SoQuemPodeUsa(Type usado, Type quemPode)
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.Application(\.|$)")
            .And().AreNot(usado).And().AreNot(quemPode).And().AreNot(typeof(RegistroDasConvocacoesNaApplication))
            .Should().NotDependOnAnyTypesThat().HaveFullName(usado.FullName!)
            .Because("quem chama a consulta não pode ter transação aberta, e outro uso precisa ser conferido antes de entrar aqui");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
