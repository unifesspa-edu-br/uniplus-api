namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Domain;
using ArchUnitNET.Fluent.Syntax.Elements.Members.MethodMembers;
using ArchUnitNET.Fluent.Syntax.Elements.Types;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Selecao.API.Authorization;
using Unifesspa.UniPlus.Selecao.API.Controllers;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using Type = System.Type;

public sealed class DocumentoDoResultadoPorOrigemTests
{
    private const string Repositorio = "Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories.DocumentosDoResultadoRepository";

    private static readonly Architecture Arquitetura = ArquiteturaDaSelecao.Produto;

    private static readonly Type[] Geracao = [typeof(GeracaoDoDocumentoDoResultado), typeof(FimDaGeracaoDoDocumento)];

    private static readonly Type[] Controladores =
    [
        typeof(DocumentosDoResultadoController),
        typeof(DocumentosAssinadosDaClassificacaoController),
    ];

    [Fact(DisplayName = "As ações dos documentos do resultado exigem permissão no item da classificação")]
    public void AcoesDosDocumentos_ExigemPermissaoNoItem() =>
        RegraDaPermissao(Controladores).Check(Arquitetura);

    [Fact(DisplayName = "A regra encontra as seis ações dos documentos do resultado")]
    public void AcoesDosDocumentos_EncontradasPelaRegra() =>
        Acoes(Controladores).GetObjects(Arquitetura).Should().HaveCount(6);

    [Fact(DisplayName = "A regra reprova uma ação sem permissão no item da classificação")]
    public void AcaoSemPermissao_RegraReprova() =>
        RegraDaPermissao([typeof(ControladorSemPermissao)]).Evaluate(Arquitetura)
            .Should().Contain(static resultado => !resultado.Passed);

    [Fact(DisplayName = "Só a geração lê documentos do resultado apenas pelo identificador")]
    public void LeituraPorIdentificador_SoNaGeracao() =>
        RegraDaLeituraPorIdentificador(Types().That().AreNot(Geracao).And().AreNotNestedIn(Geracao)
            .And().DoNotHaveFullName(Repositorio).And().DoNotHaveFullNameStartingWith(Repositorio + "+"))
            .Check(Arquitetura);

    [Theory(DisplayName = "A regra reconhece as leituras na geração, inclusive em métodos assíncronos")]
    [InlineData(typeof(GeracaoDoDocumentoDoResultado))]
    [InlineData(typeof(FimDaGeracaoDoDocumento))]
    public void LeituraPorIdentificador_NaGeracao_RegraReprova(Type tipo) =>
        RegraDaLeituraPorIdentificador(Types().That().Are(tipo).Or().AreNestedIn(tipo))
            .Evaluate(Arquitetura).Should().Contain(static resultado => !resultado.Passed);

    [Theory(DisplayName = "A regra encontra cada leitura apenas pelo identificador")]
    [InlineData(nameof(IDocumentosDoResultadoRepository.ObterAsync))]
    [InlineData(nameof(IDocumentosDoResultadoRepository.ObterParaAlteracaoAsync))]
    public void LeituraPorIdentificador_MetodoDoRepositorio_Encontrado(string nome) =>
        LeituraPorIdentificador(nome).GetObjects(Arquitetura).Should().ContainSingle();

    private static TypesShouldConjunctionWithDescription RegraDaLeituraPorIdentificador(GivenTypesConjunction tipos) =>
        tipos.Should().NotCallAny(LeituraPorIdentificador(nameof(IDocumentosDoResultadoRepository.ObterAsync)))
            .AndShould().NotCallAny(LeituraPorIdentificador(nameof(IDocumentosDoResultadoRepository.ObterParaAlteracaoAsync)))
            .Because("a leitura apenas pelo identificador é reservada à geração do documento do resultado");

    private static GivenMethodMembersConjunction LeituraPorIdentificador(string nome) =>
        MethodMembers().That().AreDeclaredIn(typeof(IDocumentosDoResultadoRepository)).And().HaveNameStartingWith(nome + "(");

    private static MethodMembersShouldConjunctionWithDescription RegraDaPermissao(Type[] tipos) =>
        Acoes(tipos).Should().HaveAnyAttributes(typeof(ExigePermissaoNoItemDaClassificacaoAttribute))
            .Because("o acesso aos documentos do resultado exige permissão no item da classificação");

    private static GivenMethodMembersConjunction Acoes(Type[] tipos) =>
        MethodMembers().That().AreDeclaredIn(tipos).And().HaveAnyAttributes(typeof(HttpGetAttribute), typeof(HttpPostAttribute));

    private sealed class ControladorSemPermissao : ControllerBase
    {
        [HttpGet]
        public OkResult Consultar() => Ok();
    }
}
