namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

/// <summary>
/// O formulário que o candidato vê vem do documento congelado na publicação. Se a leitura dependesse do leitor do
/// catálogo de dados do candidato, alterar ou inativar uma descrição no cadastro mudaria a resposta de uma versão já
/// publicada.
/// </summary>
public sealed class FormularioApresentadoSemCatalogoVivoTests
{
    private const string LeitorDoCatalogo = "Unifesspa.UniPlus.Configuracao.Contracts.IFatoCandidatoReader";
    private const string LeituraDoFormulario = "Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos.ObterFormularioApresentadoQueryHandler";
    private const string EscritaDoFormulario = "Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos.DefinirFormularioCommandHandler";

    private static readonly Architecture Arquitetura = ArquiteturaDaSelecao.Produto;

    private static GivenTypesConjunction Tipo(string nomeCompleto) => Types().That().HaveFullName(nomeCompleto);

    [Fact(DisplayName = "A leitura do formulário apresentado não depende do leitor do catálogo vivo de dados do candidato")]
    public void LeituraDoFormulario_NaoDependeDoLeitorDoCatalogo()
    {
        Tipo(LeituraDoFormulario).Should().Exist().Check(Arquitetura);

        Tipo(LeituraDoFormulario).Should().NotDependOnAnyTypesThat().HaveFullName(LeitorDoCatalogo).Check(Arquitetura);
    }

    [Fact(DisplayName = "Controle: a mesma regra reprova a escrita do formulário, que consulta o catálogo vivo para conferir o que declara")]
    public void Controle_RegraReprovaTipoQueDependeDoLeitorDoCatalogo()
    {
        IEnumerable<EvaluationResult> resultados = Tipo(EscritaDoFormulario).Should().NotDependOnAnyTypesThat().HaveFullName(LeitorDoCatalogo).Evaluate(Arquitetura);

        resultados.Should().Contain(static r => !r.Passed);
    }
}
