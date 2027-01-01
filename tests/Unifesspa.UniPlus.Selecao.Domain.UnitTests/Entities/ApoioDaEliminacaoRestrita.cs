namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaCoerenciaDaConsequencia;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;

/// <summary>Os processos e as exigências que os testes da eliminação restrita montam.</summary>
internal static class ApoioDaEliminacaoRestrita
{
    private const string Eliminacao = "ELIMINA_DO_PROCESSO";

    /// <summary>A oferta pela Lei 12.711, com ampla concorrência, em que nenhuma modalidade declara ação de indeferimento.</summary>
    internal static ProcessoSeletivo ProcessoComCota() => NovoProcessoComModalidade(NovaModalidadeComAcao(
        "LB_PPI", NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.DentroDaReservaLegal, acaoQuandoIndeferido: null));

    internal static ProcessoSeletivo ProcessoComAcrescimo()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        ConfiguracaoDoFada fada = ConfiguracaoDoFada.Criar(
            ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", HashFixo), 1.2m, null, FormularioDeTeste.DadoBooleanoDaInscricao,
            new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA", "PORTARIA", "Portaria", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!;
        processo.DefinirFada(true, fada).IsSuccess.Should().BeTrue();
        return processo;
    }

    internal static ProcessoSeletivo ProcessoComBancaQueElimina(string modalidade)
    {
        ProcessoSeletivo processo = ConsequenciasDasBancasTests.ProcessoComBanca(ConsequenciaDoDescumprimento.EliminaDoProcesso);
        Definir(processo, Documento(ConsequenciasDasBancasTests.ExigenciaDaEtapa(processo, modalidade)));
        return processo;
    }

    internal static CondicaoGatilho Modalidade(string codigo, int alternativa = 0) =>
        CondicaoGatilho.Criar(alternativa, "MODALIDADE", Operador.Igual, JsonSerializer.SerializeToElement(codigo)).Value!;

    internal static CondicaoGatilho PeloAcrescimo(bool valor) =>
        CondicaoGatilho.Criar(0, FormularioDeTeste.DadoBooleanoDaInscricao, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    internal static DocumentoExigido Exigencia(ProcessoSeletivo processo, params CondicaoGatilho[] condicoes) =>
        Construir(processo, new IndeferimentoDoDocumento(false, Eliminacao, [BaseLegalResolvidaQualquer()]), condicoes);

    /// <summary>A exigência pedida a todos, com eliminação: alcança todas as modalidades, inclusive a ampla.</summary>
    internal static DocumentoExigido ExigenciaPedidaDeTodos(ProcessoSeletivo processo) =>
        Construir(processo, new IndeferimentoDoDocumento(false, Eliminacao, [BaseLegalResolvidaQualquer()]), [], Aplicabilidade.Geral);

    /// <summary>A exigência com a consequência dada no descumprimento.</summary>
    internal static DocumentoExigido ExigenciaComConsequencia(ProcessoSeletivo processo, string consequencia, params CondicaoGatilho[] condicoes) =>
        Construir(processo, new IndeferimentoDoDocumento(false, consequencia, [BaseLegalResolvidaQualquer()]), condicoes);

    /// <summary>A exigência que só o grupo leva à consequência.</summary>
    internal static DocumentoExigido ItemDoGrupo(ProcessoSeletivo processo, params CondicaoGatilho[] condicoes) =>
        Construir(processo, new IndeferimentoDoDocumento(false, null, []), condicoes);

    internal static RegraDeComprovacao Documento(DocumentoExigido exigencia) =>
        RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0).Value!;

    internal static RegraDeComprovacao Grupo(params DocumentoExigido[] itens) => RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, Eliminacao), 1,
        [BaseLegalDaComprovacao.Criar("Lei 12.711/2012", TipoAbrangencia.Federal, StatusBaseLegal.Resolvido, null).Value!],
        [.. itens.Select(Documento)]).Value!;

    internal static void Definir(ProcessoSeletivo processo, params RegraDeComprovacao[] regras) =>
        processo.DefinirDocumentosExigidos(regras).IsSuccess.Should().BeTrue();

    internal static AvisoConformidade[] Avisos(ProcessoSeletivo processo) =>
        [.. AvisosDaEliminacao.Da(processo.Declaracao(), DadosDeModalidadeDeTeste.DoCatalogo)];

    internal static void ConferirAvisoDaModalidade(ProcessoSeletivo processo) =>
        Avisos(processo).Should().ContainSingle(aviso => aviso.Codigo == CodigosDeAvisoDeConformidade.EliminacaoRestritaAModalidade);

    internal static DocumentoExigido ExigenciaUnica(ProcessoSeletivo processo, Aplicabilidade aplicabilidade, ConsequenciaDoDescumprimento consequencia)
    {
        DocumentoExigido exigencia = processo.DocumentosExigidos.Should().ContainSingle().Subject;
        exigencia.Aplicabilidade.Should().Be(aplicabilidade);
        exigencia.ConsequenciaDoDescumprimento.Should().Be(consequencia);
        return exigencia;
    }

    private static DocumentoExigido Construir(
        ProcessoSeletivo processo, IndeferimentoDoDocumento indeferimento, CondicaoGatilho[] condicoes,
        Aplicabilidade aplicabilidade = Aplicabilidade.Condicional) =>
        new DocumentoExigidoBuilder()
            .ComMomento(new MomentoDaExigencia(processo.CronogramaFases.Single().Id, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(aplicabilidade, condicoes))
            .ComIndeferimento(indeferimento)
            .ComPrazoDeEmissao(new PrazoDeEmissaoBuilder().SemPrazo().Construir())
            .ComValidade(new ValidadeDoDocumentoBuilder().NaoExige().Construir())
            .Construir();
}
