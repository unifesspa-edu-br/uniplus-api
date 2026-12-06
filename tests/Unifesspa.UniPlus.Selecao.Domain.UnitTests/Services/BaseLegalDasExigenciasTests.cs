namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BaseLegalDasExigenciasTests
{
    private static bool TodasResolvidas(DocumentoExigido[] exigencias) => Recusas(exigencias).Count == 0;

    private static IReadOnlyList<Unifesspa.UniPlus.Kernel.Results.FieldError> Recusas(DocumentoExigido[] exigencias)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas,
            new ExigenciasDeclaradas(exigencias, []), original.Coleta, original.DivulgacaoETaxa);
        return BaseLegalDasExigencias.Recusas(configuracao);
    }

    private static DocumentoExigidoBaseLegal Base(TipoAbrangencia abrangencia, StatusBaseLegal status) =>
        DocumentoExigidoBaseLegal.Criar("Referência qualquer", abrangencia, status, null).Value!;

    private static DocumentoExigido Exigencia(
        bool obrigatorio, string? consequenciaDoDescumprimento, params DocumentoExigidoBaseLegal[] basesLegais) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "IDENTIDADE", "Documento de identidade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(Guid.CreateVersion7(), null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(obrigatorio, consequenciaDoDescumprimento, basesLegais))
            .ComRequisitos(new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    [Fact]
    public void Recusas_DuasExigenciasSemBase_DevolveCamposEmOrdem()
    {
        Recusas([Exigencia(true, null), Exigencia(true, null)]).Select(causa => (causa.Field, causa.Error.Code)).Should().Equal(
            ("documentosExigidos.exigencias[0]", "ProcessoSeletivo.ConformidadeInsuficiente"),
            ("documentosExigidos.exigencias[1]", "ProcessoSeletivo.ConformidadeInsuficiente"));
    }

    [Fact]
    public void TodasResolvidas_OpcionalSemEfeitoESemBase_Aceita() =>
        TodasResolvidas([Exigencia(false, "SEM_EFEITO_NO_RESULTADO")]).Should().BeTrue();

    [Fact(DisplayName = "CA-03: processo sem exigência que determina resultado é trivialmente satisfeito (semântica vazia)")]
    public void TodasResolvidas_SemExigenciaQueDeterminaResultado_RetornaTrue()
    {
        DocumentoExigido facultativa = Exigencia(obrigatorio: false, consequenciaDoDescumprimento: null);

        TodasResolvidas([facultativa]).Should().BeTrue();
    }

    [Fact]
    public void TodasResolvidas_ObrigatoriaSemEfeitoESemBase_Aceita()
    {
        DocumentoExigido exigencia = Exigencia(true, "SEM_EFEITO_NO_RESULTADO");
        TodasResolvidas([exigencia]).Should().BeTrue();
    }

    [Fact(DisplayName = "Nenhuma exigência configurada é trivialmente satisfeita (contraprova)")]
    public void TodasResolvidas_ColecaoVazia_RetornaTrue() =>
        TodasResolvidas([]).Should().BeTrue();

    [Fact(DisplayName = "CA-02: exigência obrigatória com base RESOLVIDO satisfaz o gate")]
    public void TodasResolvidas_ObrigatoriaComBaseResolvida_RetornaTrue()
    {
        DocumentoExigido exigencia = Exigencia(
            obrigatorio: true, consequenciaDoDescumprimento: null, Base(TipoAbrangencia.Federal, StatusBaseLegal.Resolvido));

        TodasResolvidas([exigencia]).Should().BeTrue();
    }

    [Fact(DisplayName = "CA-04: InternaEdital RESOLVIDO conta sozinha")]
    public void TodasResolvidas_InternaEditalResolvida_RetornaTrue()
    {
        DocumentoExigido exigencia = Exigencia(
            obrigatorio: true, consequenciaDoDescumprimento: null, Base(TipoAbrangencia.InternaEdital, StatusBaseLegal.Resolvido));

        TodasResolvidas([exigencia]).Should().BeTrue();
    }

    [Fact(DisplayName = "Exigência que determina resultado por consequência (não por Obrigatorio) também exige base resolvida")]
    public void TodasResolvidas_ComConsequenciaSemBase_RetornaFalse()
    {
        DocumentoExigido exigencia = Exigencia(obrigatorio: false, consequenciaDoDescumprimento: "ELIMINA_DO_PROCESSO");

        TodasResolvidas([exigencia]).Should().BeFalse();
    }

    [Fact(DisplayName = "Exigência que determina resultado sem nenhuma base legal reprova o gate")]
    public void TodasResolvidas_SemBaseLegal_RetornaFalse()
    {
        DocumentoExigido exigencia = Exigencia(obrigatorio: true, consequenciaDoDescumprimento: null);

        TodasResolvidas([exigencia]).Should().BeFalse();
    }

    [Fact(DisplayName = "Exigência que determina resultado só com base PENDENTE reprova o gate")]
    public void TodasResolvidas_SoBasePendente_RetornaFalse()
    {
        DocumentoExigido exigencia = Exigencia(
            obrigatorio: true, consequenciaDoDescumprimento: null, Base(TipoAbrangencia.Federal, StatusBaseLegal.Pendente));

        TodasResolvidas([exigencia]).Should().BeFalse();
    }

    [Fact(DisplayName = "Mistura de PENDENTE e RESOLVIDO na mesma exigência satisfaz o gate (contraprova)")]
    public void TodasResolvidas_PendenteEResolvidaJuntas_RetornaTrue()
    {
        DocumentoExigido exigencia = Exigencia(
            obrigatorio: true,
            consequenciaDoDescumprimento: null,
            Base(TipoAbrangencia.Federal, StatusBaseLegal.Pendente),
            Base(TipoAbrangencia.Estadual, StatusBaseLegal.Resolvido));

        TodasResolvidas([exigencia]).Should().BeTrue();
    }

    [Fact(DisplayName = "Uma exigência sem base entre várias reprova o gate mesmo com as outras satisfeitas")]
    public void TodasResolvidas_UmaExigenciaSemBaseEntreVarias_RetornaFalse()
    {
        DocumentoExigido comBase = Exigencia(
            obrigatorio: true, consequenciaDoDescumprimento: null, Base(TipoAbrangencia.Federal, StatusBaseLegal.Resolvido));
        DocumentoExigido semBase = Exigencia(obrigatorio: true, consequenciaDoDescumprimento: null);

        TodasResolvidas([comBase, semBase]).Should().BeFalse();
    }
}
