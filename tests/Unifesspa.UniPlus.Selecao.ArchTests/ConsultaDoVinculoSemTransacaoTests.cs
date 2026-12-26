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
    [Fact(DisplayName = "Na aplicação, só um serviço usa a porta do sistema acadêmico")]
    public void Aplicacao_UmCaminhoSoAteOSistemaAcademico()
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.Application(\.|$)")
            .And().AreNot(typeof(ConsultaAoSistemaAcademico))
            .Should().NotDependOnAnyTypesThat().HaveFullName(typeof(IConsultaDoVinculoAtivo).FullName!)
            .Because("o tamanho dos grupos, o tempo da espera e a falta de resposta são tratados nele, para todos");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    [Theory(DisplayName = "Os comandos que verificam o vínculo dispensam a transação")]
    [InlineData(typeof(VerificarVinculoNaConvocacaoCommandHandler))]
    [InlineData(typeof(VerificarVinculoDosConvocadosCommandHandler))]
    public void Verificacoes_DispensamATransacao(Type handler)
    {
        IArchRule regra = MethodMembers().That().AreDeclaredIn(handler)
            .And().HaveNameStartingWith("Handle(")
            .Should().HaveAnyAttributes(typeof(NonTransactionalAttribute))
            .Because("a transação aberta antes da consulta seguraria uma conexão do banco por pessoa durante a espera");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }

    [Fact(DisplayName = "Na aplicação, só as verificações previstas e a consulta das inscrições chegam ao sistema acadêmico")]
    public void Aplicacao_SoQuemEstaPrevistoChegaAConsulta()
    {
        SoQuemPodeUsa(typeof(ConsultaAoSistemaAcademico), typeof(ConsultaDoVinculoPorChamada), typeof(ConsultaDoVinculoDasInscricoes));
        SoQuemPodeUsa(typeof(ConsultaDoVinculoPorChamada), typeof(VerificacaoDoVinculoNaConvocacao), typeof(VerificacaoDoVinculoDosConvocados));
        SoQuemPodeUsa(typeof(VerificacaoDoVinculoNaConvocacao), typeof(VerificarVinculoNaConvocacaoCommandHandler));
        SoQuemPodeUsa(typeof(VerificacaoDoVinculoDosConvocados), typeof(VerificarVinculoDosConvocadosCommandHandler));
    }

    private static void SoQuemPodeUsa(Type usado, params Type[] quemPode)
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Selecao\.Application(\.|$)")
            .And().AreNot([usado, typeof(RegistroDasConvocacoesNaApplication), .. quemPode])
            .Should().NotDependOnAnyTypesThat().HaveFullName(usado.FullName!)
            .Because("quem chama a consulta não pode ter transação aberta, e outro uso precisa ser conferido antes de entrar aqui");

        regra.Check(ArquiteturaDaSelecao.Produto);
    }
}
