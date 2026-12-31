namespace Unifesspa.UniPlus.ArchTests.SolutionRules;

using ArchUnitNET.Fluent;
using ArchUnitNET.xUnit;

using Unifesspa.UniPlus.ArchTests.TestSupport;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Ingresso.Application.Queries.Chamadas;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Contracts;

using Wolverine.Attributes;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// Fora das consultas, só dispensa a transação quem espera outro sistema: a transação aberta antes da espera seguraria uma
/// conexão do banco. Outro uso precisa ser conferido antes de entrar aqui.
/// </summary>
public sealed class OperacoesSemTransacaoTests
{
    [Fact(DisplayName = "Fora das consultas, vínculo, e-mail, documento do resultado e salas da sessão dispensam a transação")]
    public void ForaDasConsultas_VinculoEmailDocumentoESalasDispensamATransacao()
    {
        IArchRule regra = MethodMembers().That().HaveAnyAttributes(typeof(NonTransactionalAttribute))
            .And().AreNotDeclaredIn(Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\..+\.Queries(\.|$)"))
            .Should().BeDeclaredIn(typeof(VerificarVinculoNaConvocacaoCommandHandler))
            .OrShould().BeDeclaredIn(typeof(VerificarVinculoDosConvocadosCommandHandler)).OrShould().BeDeclaredIn(typeof(EntregaDeEmail))
            .OrShould().BeDeclaredIn(typeof(GerarDocumentoDoResultadoHandler))
            .OrShould().BeDeclaredIn(typeof(AtualizarSalasDaSessaoHandler))
            .Because("as demais operações gravam e precisam da transação aberta para elas");

        regra.Check(ArquiteturaDasTravas.Produto);
    }

    [Fact(DisplayName = "No Ingresso, só a consulta da proposta, sem transação, espera o sistema acadêmico")]
    public void Ingresso_SoAConsultaDaPropostaEsperaOSistemaAcademico()
    {
        SoQuemPodeUsa(typeof(IConsultaDoVinculoDasInscricoes), typeof(ConsultaDosVinculosDaProposta));
        SoQuemPodeUsa(typeof(ConsultaDosVinculosDaProposta), typeof(ConsultarVinculosDaPropostaQueryHandler));
        IArchRule semTransacao = MethodMembers().That().AreDeclaredIn(typeof(ConsultarVinculosDaPropostaQueryHandler))
            .And().HaveNameStartingWith("Handle(")
            .Should().HaveAnyAttributes(typeof(NonTransactionalAttribute))
            .Because("a transação aberta antes da consulta seguraria uma conexão do banco durante a espera");

        semTransacao.Check(ArquiteturaDasTravas.Produto);
    }

    private static void SoQuemPodeUsa(Type usado, Type quemPode)
    {
        IArchRule regra = Types().That().ResideInNamespaceMatching(@"^Unifesspa\.UniPlus\.Ingresso\.Application(\.|$)")
            .And().AreNot(usado, quemPode)
            .Should().NotDependOnAnyTypesThat().HaveFullName(usado.FullName!)
            .Because("quem espera o sistema acadêmico não pode ter transação aberta, e outro uso precisa ser conferido antes de entrar aqui");

        regra.Check(ArquiteturaDasTravas.Produto);
    }

    [Fact]
    public void ConsultaDosVinculosDasManifestacoes_NaoAbreTransacao()
    {
        IArchRule regra = MethodMembers().That().AreDeclaredIn(typeof(ListarVinculosDasManifestacoesDaChamadaQueryHandler))
            .And().HaveNameStartingWith("Handle(")
            .Should().HaveAnyAttributes(typeof(NonTransactionalAttribute));
        regra.Check(ArquiteturaDasTravas.Produto);
    }
}
