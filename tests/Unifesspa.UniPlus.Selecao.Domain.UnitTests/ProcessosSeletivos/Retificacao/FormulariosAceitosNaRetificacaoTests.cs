namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FormulariosAceitosNaRetificacaoTests
{
    private static FormularioDeclarado Formulario(string codigo, bool obrigatorio) => new(CodigoDoFormulario.Criar(codigo).Value!, null, obrigatorio);
    private static AlteracoesDoDocumento.Alteracao Alteracao(string? codigo, string? campo, string ponteiro, TipoDaAlteracao tipo) =>
        new("/formularios", codigo, campo, ponteiro, tipo);

    [Fact]
    public void Conferir_FormularioObrigatorioDeFaseRetirada_AceitaRetirada()
    {
        Guid fase = Guid.NewGuid();
        FormularioDeclarado formulario = new(CodigoDoFormulario.Criar("BASE").Value!, fase, true);
        AlteracoesDoDocumento alteracoes = new([
            new(AlteracoesDoDocumento.BlocoDasFases, "FASE", null, "/cronograma/fases", TipoDaAlteracao.ParteRetirada),
            Alteracao("BASE", null, "/formularios", TipoDaAlteracao.ParteRetirada)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [formulario], null, new HashSet<Guid> { fase }).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_FormularioObrigatorioSemFaseRetirada_Recusa(bool temFase)
    {
        Guid fase = Guid.NewGuid();
        FormularioDeclarado formulario = new(CodigoDoFormulario.Criar("BASE").Value!, temFase ? fase : null, true);
        AlteracoesDoDocumento alteracoes = new([Alteracao("BASE", null, "/formularios", TipoDaAlteracao.ParteRetirada)]);
        IReadOnlyList<FieldError> recusas = AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [formulario], null, new HashSet<Guid> { Guid.NewGuid() });
        recusas.Should().BeEquivalentTo(AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [formulario]));
        recusas.Select(static r => (r.Field, r.Error.Code, r.Error.Message)).Should().Equal(
            ("/formularios", RetificacaoErrorCodes.AlteracaoAindaNaoAceita, "O formulário 'BASE' é obrigatório e não pode ser retirado; só o facultativo pode."));
    }

    [Fact]
    public void Conferir_InclusaoReordenacaoMudancaERetiradas_RecusaCadaAlteracaoNaOrdem()
    {
        AlteracoesDoDocumento alteracoes = new([
            Alteracao("NOVO", null, "/formularios/0", TipoDaAlteracao.ParteIncluidaForaDoFim),
            Alteracao("MANTIDO", "obrigatorio", "/formularios/1/obrigatorio", TipoDaAlteracao.CampoAlterado),
            Alteracao(null, null, "/formularios", TipoDaAlteracao.OrdemAlterada),
            Alteracao("PRIMEIRO", null, "/formularios", TipoDaAlteracao.ParteRetirada),
            Alteracao("SEGUNDO", null, "/formularios", TipoDaAlteracao.ParteRetirada)]);
        IReadOnlyList<FieldError> recusas = AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null,
            [Formulario("PRIMEIRO", true), Formulario("SEGUNDO", true), Formulario("MANTIDO", true)]);
        recusas.Select(static r => r.Field).Should().Equal("/formularios/0", "/formularios/1/obrigatorio", "/formularios", "/formularios", "/formularios");
    }

    [Fact]
    public void Conferir_InclusaoRetiradaFacultativaEObrigatoriedade_Aceita()
    {
        AlteracoesDoDocumento alteracoes = new([
            Alteracao("NOVO", null, "/formularios/1", TipoDaAlteracao.ParteIncluida),
            Alteracao("OPCIONAL", null, "/formularios", TipoDaAlteracao.ParteRetirada),
            Alteracao("OUTRO", "obrigatorio", "/formularios/0/obrigatorio", TipoDaAlteracao.CampoAlterado)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [Formulario("OPCIONAL", false), Formulario("OUTRO", false)]).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_DuasRetiradasObrigatorias_IdentificaCadaCodigoNaOrdem()
    {
        AlteracoesDoDocumento alteracoes = new([
            Alteracao("PRIMEIRO", null, "/formularios", TipoDaAlteracao.ParteRetirada),
            Alteracao("SEGUNDO", null, "/formularios", TipoDaAlteracao.ParteRetirada)]);
        IReadOnlyList<FieldError> recusas = AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [Formulario("PRIMEIRO", true), Formulario("SEGUNDO", true)]);
        recusas.Select(r => r.Error.Message).Should().Equal(
            "O formulário 'PRIMEIRO' é obrigatório e não pode ser retirado; só o facultativo pode.",
            "O formulário 'SEGUNDO' é obrigatório e não pode ser retirado; só o facultativo pode.");
    }

    [Theory]
    [InlineData(TipoDaAlteracao.ParteRetirada, null, "/formularios")]
    [InlineData(TipoDaAlteracao.CampoAlterado, "obrigatorio", "/formularios/0/obrigatorio")]
    public void Conferir_SemBase_Recusa(TipoDaAlteracao tipo, string? campo, string ponteiro)
    {
        AlteracoesAceitasNaRetificacao.Conferir(new([Alteracao("BASE", campo, ponteiro, tipo)]))
            .Select(static r => (r.Field, r.Error.Code)).Should().Equal((ponteiro, RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Fact]
    public void Conferir_ChaveNula_RecusaInclusao()
    {
        AlteracoesAceitasNaRetificacao.Conferir(new([Alteracao(null, null, "/formularios/0", TipoDaAlteracao.ParteIncluida)]))
            .Select(static r => (r.Field, r.Error.Code)).Should().Equal(("/formularios/0", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Fact]
    public void Conferir_CodigoRepetidoNaBase_ComFacultativoAceitaRetirada()
    {
        AlteracoesDoDocumento alteracoes = new([Alteracao("BASE", null, "/formularios", TipoDaAlteracao.ParteRetirada)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [Formulario("BASE", true), Formulario("BASE", false)]).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ReinclusaoDeFacultativoComCampoDiferente_RecusaCampo()
    {
        AlteracoesDoDocumento retirada = new([Alteracao("BASE", null, "/formularios", TipoDaAlteracao.ParteRetirada)]);
        AlteracoesAceitasNaRetificacao.Conferir(retirada, null, [Formulario("BASE", false)]).Should().BeEmpty();
        AlteracoesDoDocumento alteracoes = new([
            Alteracao("BASE", null, "/formularios/0", TipoDaAlteracao.ParteIncluida),
            Alteracao("BASE", "titulo", "/formularios/0/titulo", TipoDaAlteracao.CampoAlterado)]);
        AlteracoesAceitasNaRetificacao.Conferir(alteracoes, null, [])
            .Select(static r => (r.Field, r.Error.Code)).Should().Equal(("/formularios/0/titulo", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Fact]
    public void Conferir_TituloDeMantido_RecusaCampo()
    {
        AlteracoesAceitasNaRetificacao.Conferir(new([Alteracao("BASE", "titulo", "/formularios/0/titulo", TipoDaAlteracao.CampoAlterado)]), null, [Formulario("BASE", false)])
            .Select(static r => (r.Field, r.Error.Code)).Should().Equal(("/formularios/0/titulo", RetificacaoErrorCodes.AlteracaoAindaNaoAceita));
    }

    [Theory]
    [InlineData(TipoDaAlteracao.CampoAlterado, "obrigatorio", "/formularios/0/obrigatorio", "O formulário 'BASE' é obrigatório e não passa a facultativo.")]
    [InlineData(TipoDaAlteracao.CampoAlterado, "faseChave", "/formularios/0/faseChave", "O formulário não muda de fase: retire-o e inclua outro com outro código.")]
    [InlineData(TipoDaAlteracao.ParteIncluidaForaDoFim, null, "/formularios/0", "O formulário novo só pode ser incluído depois dos que continuam.")]
    [InlineData(TipoDaAlteracao.OrdemAlterada, null, "/formularios", "A ordem dos formulários que continuam não pode mudar.")]
    public void Conferir_AlteracaoNaoAceita_Orienta(TipoDaAlteracao tipo, string? campo, string ponteiro, string mensagem)
    {
        AlteracoesDoDocumento.Alteracao alteracao = Alteracao("BASE", campo, ponteiro, tipo);
        AlteracoesAceitasNaRetificacao.Conferir(new([alteracao]), null, [Formulario("BASE", true)])
            .Should().ContainSingle().Which.Error.Message.Should().Be(mensagem);
    }
}
