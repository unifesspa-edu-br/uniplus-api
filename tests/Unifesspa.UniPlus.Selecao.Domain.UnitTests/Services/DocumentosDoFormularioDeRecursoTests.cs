namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

/// <summary>
/// O formulário de recurso pode ficar na fase da inscrição: os documentos dele não são pedidos a quem se inscreve.
/// A inscrição e o recurso têm, cada um, um documento próprio e um grupo "um ou outro".
/// </summary>
public sealed class DocumentosDoFormularioDeRecursoTests
{
    private static readonly CodigoDoFormulario Recurso = CodigoDoFormulario.Criar("RECURSO_DA_INSCRICAO").Value!;

    private static CodigoDoFormulario Inscricao => FormularioDeTeste.FormularioDaInscricao;

    private static CodigoDoFormulario Habilitacao => FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao);

    [Fact(DisplayName = "A avaliação não traz documento nem pendência do formulário de recurso")]
    public void Avaliacao_SemDocumentoNemPendenciaDoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        DocumentosDaInscricao documentos = Avaliar(cenario.Configuracao, []).Documentos;

        documentos.Itens.Select(static d => d.Documento.Id).Should().BeEquivalentTo(cenario.IdsForaDoRecurso());
        documentos.PendenciasPorFase.Should().ContainSingle().Which.Value.Select(static p => p.DadoCodigo).Should().Equal(BaixaRenda);
    }

    [Fact(DisplayName = "O grupo do recurso sai inteiro, e o da inscrição continua pedindo um dos dois documentos")]
    public void Avaliacao_GrupoDaInscricaoMantemOMinimo()
    {
        Cenario cenario = Cenario.Montar();

        DocumentosDaInscricao documentos = Avaliar(cenario.Configuracao, []).Documentos;

        GrupoDeComprovacao[] grupos = [.. documentos.Itens.SelectMany(static d => d.Grupos)];
        grupos.Should().HaveCount(2).And.OnlyContain(static g => g.Minimo == 1);
        grupos.Select(static g => g.GrupoId).Distinct().Should().ContainSingle();
        documentos.Ausentes.Should().ContainSingle().Which.Alternativas.Select(static d => d.Id)
            .Should().BeEquivalentTo(cenario.GrupoDaInscricao.Select(static d => d.Id));
    }

    [Fact(DisplayName = "As dependências não citam o dado que só um documento do recurso usa")]
    public void Dependencias_SemODadoDoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        AvaliacaoDaInscricao.Dependencias(cenario.Configuracao).Dados.Should().Equal(BaixaRenda);
    }

    [Fact(DisplayName = "O comprovante não mostra o documento do recurso")]
    public void Comprovante_SemODocumentoDoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        IReadOnlyList<DocumentoDoComprovante> comprovante =
            DocumentosDoComprovante.Compor(Avaliar(cenario.Configuracao, []).Documentos, []);

        comprovante.Select(static d => d.ExigenciaId).Should().NotContain(cenario.IdsDoRecurso());
    }

    private sealed record Cenario(
        ConfiguracaoAvaliavel Configuracao, DocumentoExigido NaInscricao, DocumentoExigido NaHabilitacao, DocumentoExigido NoRecurso,
        DocumentoExigido[] GrupoDaInscricao, DocumentoExigido[] GrupoDoRecurso)
    {
        internal IEnumerable<Guid> IdsForaDoRecurso() => [NaInscricao.Id, NaHabilitacao.Id, .. GrupoDaInscricao.Select(static d => d.Id)];

        internal IEnumerable<Guid> IdsDoRecurso() => [NoRecurso.Id, .. GrupoDoRecurso.Select(static d => d.Id)];

        internal static Cenario Montar()
        {
            DocumentoExigido naInscricao = Exigencia(Inscricao, FaseDaInscricao, BaixaRenda);
            DocumentoExigido naHabilitacao = Exigencia(Habilitacao, FaseDaHabilitacao);
            DocumentoExigido noRecurso = Exigencia(Recurso, FaseDaInscricao, PediuFator);
            DocumentoExigido[] daInscricao = [Exigencia(Inscricao, FaseDaInscricao), Exigencia(Inscricao, FaseDaInscricao)];
            DocumentoExigido[] doRecurso = [Exigencia(Recurso, FaseDaInscricao), Exigencia(Recurso, FaseDaInscricao)];
            List<RegraDeComprovacao> regras =
            [
                .. new[] { naInscricao, naHabilitacao, noRecurso }.Select(static (d, ordem) => RegraDeComprovacao.CriarRegraDeDocumento(d, ordem).Value!),
                UmDosDois(3, daInscricao),
                UmDosDois(4, doRecurso),
            ];

            return new Cenario(ConfiguracaoCom(regras), naInscricao, naHabilitacao, noRecurso, daInscricao, doRecurso);
        }
    }

    private static ConfiguracaoAvaliavel ConfiguracaoCom(List<RegraDeComprovacao> regras) =>
        ComRegrasSemGrupo(regras) with { FormulariosDeRecurso = new HashSet<CodigoDoFormulario> { Recurso } };

    private static RegraDeComprovacao UmDosDois(int ordem, DocumentoExigido[] documentos) =>
        RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), ordem, [],
            [.. documentos.Select(static (d, posicao) => RegraDeComprovacao.CriarRegraDeDocumento(d, posicao).Value!)]).Value!;

    /// <summary>Geral, ou condicionada à resposta afirmativa de <paramref name="dado"/>.</summary>
    private static DocumentoExigido Exigencia(CodigoDoFormulario formulario, FaseCronograma fase, string? dado = null) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COMPROVANTE", "Comprovante", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(fase.Id, null, formulario))
            .ComAplicabilidade(Aplicavel(dado))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static AplicabilidadeDaExigencia Aplicavel(string? dado) => dado is null
        ? new(Aplicabilidade.Geral, [])
        : new(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]);
}
