namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class RecusasDaBaseLegalTests
{
    private const string Codigo = ProcessoSeletivoErrorCodes.ConformidadeInsuficiente;
    private static DocumentoExigido Documento() => Exigencia(Guid.NewGuid());
    private static RegraDeComprovacao Folha() => RegraDeComprovacao.CriarRegraDeDocumento(Documento(), 0).Value!;
    private static RegraDeComprovacao Grupo(string? consequencia, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.ReidratarGrupo(Guid.NewGuid(), 0, new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, consequencia), [], itens, null);
    private static ConfiguracaoDeclarada Configuracao(DocumentoExigido[] documentos, params RegraDeComprovacao[] regras)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        return original.ComExigencias(new ExigenciasDeclaradas(documentos, regras));
    }

    [Fact]
    public void Recusas_TipoDeDocumentoLongo_MostraCodigoENomeInteiros()
    {
        string codigo = new('A', 55);
        string nome = new('B', 90);
        DocumentoExigido documento = new DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), codigo, nome, "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, [])).Criar().Value!;
        FieldError causa = BaseLegalDasExigencias.Recusas(Configuracao([documento])).Single();
        causa.Error.Message.Should().Be($"A exigência do documento {codigo} — {nome} determina o resultado e não tem base legal resolvida. Informe ao menos uma base legal resolvida.");
    }

    [Fact]
    public void Causas_DuasExigenciasEGrupoSemBase_AcumulaComRecusaDeProtecao()
    {
        DocumentoExigido documento = new DocumentoExigidoBuilder()
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComDados(["DADO_AUSENTE"]).Criar().Value!;
        ConfiguracaoDeclarada configuracao = Configuracao([documento, Documento()], Grupo("ELIMINA_DO_PROCESSO", Folha()));
        ProtecaoVigenteDasExigencias protecao = new(new Dictionary<string, ClassificacaoDeProtecao>(),
            new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());
        CondicoesParaRegistrarConfiguracao.Causas(configuracao, CadastrosDeTeste.Com(protecao: protecao))
            .Select(c => (c.Field, c.Error.Code)).Should().Equal(
                ("exigencias[0].momento.formularioCodigo", "FormularioProcesso.ExigenciaEmFormularioDeOutraFase"),
                ("exigencias[1].momento.formularioCodigo", "FormularioProcesso.ExigenciaEmFormularioDeOutraFase"),
                ("documentosExigidos.exigencias[0].dadosComprovados[0]", DocumentoExigido.DadoComprovadoForaDoProcesso),
                ("documentosExigidos.exigencias[0]", Codigo), ("documentosExigidos.exigencias[1]", Codigo),
                ("documentosExigidos.regrasDeComprovacao[0]", Codigo));
    }

    [Theory]
    [InlineData("SEM_EFEITO_NO_RESULTADO", false)]
    [InlineData("ELIMINA_DO_PROCESSO", true)]
    public void Recusas_GrupoComConsequencia_ConsideraEfeitoNoResultado(string consequencia, bool recusada)
    {
        ConfiguracaoDeclarada configuracao = Configuracao([], Grupo(consequencia, Folha()));
        BaseLegalDasExigencias.Recusas(configuracao).Select(c => (c.Field, c.Error.Code)).Should().Equal(
            recusada ? [("documentosExigidos.regrasDeComprovacao[0]", Codigo)] : []);
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()))
            .Single(item => item.Codigo == "exigencias_base_legal_nao_resolvida").Ok.Should().Be(!recusada);
    }

    [Fact]
    public void Recusas_GrupoAninhado_ApontaItem()
    {
        ConfiguracaoDeclarada configuracao = Configuracao([], Grupo(null, Folha(), Grupo("ELIMINA_DO_PROCESSO", Folha())));
        BaseLegalDasExigencias.Recusas(configuracao).Select(c => (c.Field, c.Error.Code)).Should().Equal(
            ("documentosExigidos.regrasDeComprovacao[0].itens[1]", Codigo));
    }

    [Fact]
    public void Recusas_PosicoesCanonicas_ConverteParaPosicoesEnviadas()
    {
        DocumentoExigido primeiro = Documento();
        ConfiguracaoDeclarada configuracao = Configuracao([primeiro, Documento()], Grupo("ELIMINA_DO_PROCESSO", Folha()));
        OrigemNoDocumento origem = new(new Dictionary<string, IReadOnlyList<int>>
        {
            ["documentosExigidos.exigencias"] = [2, 0],
            ["documentosExigidos.regrasDeComprovacao"] = [3],
        }, []);
        IReadOnlyList<FieldError> recusas = BaseLegalDasExigencias.Recusas(configuracao);
        PonteiroNoDocumento.Converter(recusas, origem).Select(c => (c.Field, c.Error.Code)).Should().Equal(
            ("/documentosExigidos/exigencias/2", Codigo), ("/documentosExigidos/exigencias/0", Codigo),
            ("/documentosExigidos/regrasDeComprovacao/3", Codigo));
    }
}
