namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class OfertaDosDocumentosDoModeloTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();
    private const string Caminho = "conjunto.documentos[0]";

    [Theory]
    [InlineData("MODALIDADE", "AC_PCD")]
    [InlineData("CONDICAO_ATENDIMENTO", "NAO_OFERTADA")]
    public void RecusaDaOferta_ValorNaoOfertado_UsaRecusaDoValidador(string dado, string valor)
    {
        ContextoDoCatalogo contexto = Contexto(dado, ["OUTRA"], new Dictionary<string, string> { ["AC_PCD"] = "AC_PCD — Nome da modalidade" });
        FieldError recusa = SelecaoDosDocumentosDoModelo.RecusasDaOferta(Documento(dado, "IGUAL", valor), Caminho, contexto).Single();
        recusa.Field.Should().Be(Caminho);
        recusa.Error.Code.Should().Be("PredicadoDnf.ValorForaDoDominio");
        recusa.Error.Message.Should().Be(dado == "MODALIDADE"
            ? "O valor 'AC_PCD — Nome da modalidade' da condição sobre 'MODALIDADE' não está entre os valores que o processo oferece para o dado; oferte o valor no processo ou ajuste a condição."
            : "O valor informado não está entre os valores permitidos para o dado.");
    }

    [Fact]
    public void RecusasDaOferta_DuasCondicoesEOpcaoSemOferta_AcumulaRecusas()
    {
        DocumentoExigidoDoModeloInput documento = PorOpcao([]) with
        {
            Quando = [[new("MODALIDADE", "IGUAL", JsonSerializer.SerializeToElement("AC_PCD")),
                new("CONDICAO_ATENDIMENTO", "IGUAL", JsonSerializer.SerializeToElement("OUTRA"))]],
        };
        ContextoDoCatalogo contexto = Contexto("MODALIDADE", ["AC"], new Dictionary<string, string> { ["AC_PCD"] = "AC_PCD — Nome" });
        contexto = SemOpcoesDeAtendimento(contexto);
        List<FieldError> recusas = SelecaoDosDocumentosDoModelo.RecusasDaOferta(documento, Caminho, contexto);
        recusas.Should().HaveCount(3);
        recusas.Should().Contain(e => e.Error.Code == "ProcessoSeletivo.DadoColetadoSemValoresOfertados");
        recusas.Should().Contain(e => e.Error.Message.Contains("AC_PCD — Nome", StringComparison.Ordinal));
        recusas.Should().Contain(e => e.Error.Message == "O valor informado não está entre os valores permitidos para o dado.");
    }

    private static ContextoDoCatalogo SemOpcoesDeAtendimento(ContextoDoCatalogo contexto)
    {
        Dictionary<string, DominioDeValores> dominios = new(contexto.DominiosDinamicos, StringComparer.Ordinal)
        {
            ["CONDICAO_ATENDIMENTO"] = DominioDeValores.OfertadoPeloProcesso([]),
        };
        return contexto with { DominiosDinamicos = dominios };
    }

    [Fact]
    public void RecusaDaOferta_DiferenteComValorNaoOfertado_RecusaValor()
    {
        DocumentoExigidoDoModeloInput documento = Documento("CONDICAO_ATENDIMENTO", "DIFERENTE", "NAO_OFERTADA");
        SelecaoDosDocumentosDoModelo.RecusasDaOferta(documento, Caminho, Contexto("CONDICAO_ATENDIMENTO", ["PCD"]))
            .Should().ContainSingle(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio");
    }

    [Fact]
    public void RecusaDaOferta_DadoSemOpcoes_IdentificaDocumentoEDado()
    {
        DocumentoExigidoDoModeloInput documento = PorOpcao(["LACTANTE"]);
        FieldError recusa = SelecaoDosDocumentosDoModelo.RecusasDaOferta(documento, Caminho, Contexto("CONDICAO_ATENDIMENTO", [])).Single(e => e.Error.Code == "ProcessoSeletivo.DadoColetadoSemValoresOfertados");
        recusa.Field.Should().Be(Caminho);
        recusa.Error.Code.Should().Be("ProcessoSeletivo.DadoColetadoSemValoresOfertados");
        recusa.Error.Message.Should().Contain("LAUDO_MEDICO").And.Contain("CONDICAO_ATENDIMENTO");
    }

    [Fact]
    public void RecusaDaOferta_TodasOpcoesExcetuadas_NaoRecusaENaoGeraCopia()
    {
        DocumentoExigidoDoModeloInput documento = PorOpcao(["PCD"]);
        ContextoDoCatalogo contexto = Contexto("CONDICAO_ATENDIMENTO", ["PCD"]);
        SelecaoDosDocumentosDoModelo.RecusasDaOferta(documento, Caminho, contexto).Should().BeEmpty();
        SelecaoDosDocumentosDoModelo.PorOpcaoOfertada(documento, contexto.DominiosDinamicos).Should().BeEmpty();
    }

    [Fact]
    public async Task Aplicar_DocumentoComClausulaOfertada_CopiaCondicao()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD")));
        resultado.IsSuccess.Should().BeTrue(string.Join("; ", resultado.Errors.Select(static erro => erro.Error.Message)));
        _cenario.Processo.DocumentosExigidos.Single().Condicoes.Should().Contain(c => c.Dado == "CONDICAO_ATENDIMENTO" && c.Valor.GetString() == "PCD");
    }

    [Fact]
    public async Task Aplicar_ModalidadeNaoOfertadaNoDocumento_RecusaNoDocumento()
    {
        _cenario.FaseDoCronograma("INSCRICAO");
        _cenario.DeclararAtendimentoEspecializado();
        _cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula));
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(Documento("MODALIDADE", "IGUAL", "AC_PCD")));
        FieldError recusa = resultado.Errors.Should().ContainSingle().Subject;
        recusa.Field.Should().Be("modelo.conjuntoDeDocumentos.documentosExigidos[0]");
        recusa.Error.Code.Should().Be("PredicadoDnf.ValorForaDoDominio");
        recusa.Error.Message.Should().Contain("AC_PCD").And.Contain("MODALIDADE");
    }

    [Theory]
    [InlineData(true, "AplicacaoDeModelo.FaseDoDocumentoInexistente")]
    [InlineData(false, "AplicacaoDeModelo.TipoDeDocumentoInexistente")]
    public async Task Aplicar_ModalidadeNaoOfertadaEDocumentoInvalido_AcumulaRecusas(bool faseInexistente, string codigo)
    {
        _cenario.DeclararAtendimentoEspecializado();
        _cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula));
        DocumentoExigidoDoModeloInput documento = Documento("MODALIDADE", "IGUAL", "AC_PCD");
        if (faseInexistente) documento = documento with { FaseCodigo = "INEXISTENTE" };
        else _cenario.SemTipoDeDocumento(documento.TipoDocumentoCodigo);
        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(ModeloComDocumentos(documento));
        resultado.Errors.Should().HaveCount(2);
        resultado.Errors.Should().Contain(e => e.Error.Code == "PredicadoDnf.ValorForaDoDominio");
        resultado.Errors.Should().Contain(e => e.Error.Code == codigo);
    }

    private ContextoDoCatalogo Contexto(string dado, string[] opcoes, IReadOnlyDictionary<string, string>? descricoes = null)
    {
        _cenario.DeclararAtendimentoEspecializado();
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(_cenario.Processo, _cenario.Catalogo);
        Dictionary<string, DominioDeValores> dominios = new(contexto.DominiosDinamicos, StringComparer.Ordinal)
        {
            [dado] = DominioDeValores.OfertadoPeloProcesso(opcoes, descricoes),
        };
        Dictionary<string, DescritorDadoCandidato> vocabulario = new(contexto.Vocabulario, StringComparer.Ordinal)
        {
            [dado] = DescritorDadoCandidato.Criar(dado, TipoDominioDado.CategoricoDinamico, null).Value!,
        };
        return contexto with { DominiosDinamicos = dominios, Vocabulario = vocabulario };
    }

    private static DocumentoExigidoDoModeloInput Documento(string dado, string operador, string valor) =>
        DocumentoDoModelo("LAUDO_MEDICO", "PCD") with { Quando = [[new CondicaoPrecondicaoInput(dado, operador, JsonSerializer.SerializeToElement(valor))]] };

    private static DocumentoExigidoDoModeloInput PorOpcao(string[] exceto) =>
        DocumentoDoModelo("LAUDO_MEDICO", "PCD") with { PorOpcao = new ExigenciaPorOpcaoInput("CONDICAO_ATENDIMENTO", exceto) };
}
