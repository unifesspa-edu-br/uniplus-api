namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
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
/// O formulário de recurso fica na mesma fase da habilitação: os documentos dele são pedidos só a quem avalia o recurso.
/// Cada formulário tem um documento próprio e um grupo "um ou outro".
/// </summary>
public sealed class DocumentosDoFormularioDeRecursoTests
{
    private static readonly CodigoDoFormulario Recurso = CodigoDoFormulario.Criar("RECURSO_DA_HABILITACAO").Value!;

    private static CodigoDoFormulario Habilitacao => FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Habilitacao);

    [Fact(DisplayName = "Avaliar a habilitação não traz documento, pendência nem ausência do formulário de recurso")]
    public void Habilitacao_NadaDoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        DocumentosDaInscricao documentos = AvaliarDepoisDaInscricao(cenario.DaHabilitacao()).Documentos;

        documentos.Itens.Select(static d => d.Documento.Id).Should().BeEquivalentTo(cenario.IdsDaHabilitacao());
        documentos.PendenciasPorFase.Should().ContainSingle().Which.Value.Select(static p => p.DadoCodigo).Should().Equal(BaixaRenda);
        documentos.Ausentes.Should().ContainSingle().Which.Alternativas.Select(static d => d.Id)
            .Should().BeEquivalentTo(cenario.GrupoDaHabilitacao.Select(static d => d.Id));
    }

    [Fact(DisplayName = "O grupo do recurso sai inteiro, e o da habilitação continua pedindo um dos dois documentos")]
    public void Habilitacao_GrupoMantemOMinimo()
    {
        Cenario cenario = Cenario.Montar();

        DocumentosDaInscricao documentos = AvaliarDepoisDaInscricao(cenario.DaHabilitacao()).Documentos;

        GrupoDeComprovacao[] grupos = [.. documentos.Itens.SelectMany(static d => d.Grupos)];
        grupos.Should().HaveCount(2).And.OnlyContain(static g => g.Minimo == 1);
        grupos.Select(static g => g.GrupoId).Distinct().Should().ContainSingle();
    }

    [Fact(DisplayName = "Avaliar o formulário de recurso traz só os documentos dele")]
    public void Recurso_SoOsDocumentosDele()
    {
        Cenario cenario = Cenario.Montar();

        DocumentosDaInscricao documentos = AvaliarDepoisDaInscricao(cenario.DoRecurso()).Documentos;

        documentos.Itens.Select(static d => d.Documento.Id).Should().BeEquivalentTo(cenario.IdsDoRecurso());
        documentos.Ausentes.Should().ContainSingle().Which.Alternativas.Select(static d => d.Id)
            .Should().BeEquivalentTo(cenario.GrupoDoRecurso.Select(static d => d.Id));
    }

    [Fact(DisplayName = "Na inscrição, o documento da habilitação depende de fase posterior e o do recurso não aparece")]
    public void Inscricao_DocumentoDaHabilitacaoDeFasePosterior_SemODoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        ResultadoDaAvaliacaoDaInscricao resultado = Avaliar(cenario.DaInscricao(), [], naFaseDaInscricao: true);

        resultado.Documentos.Itens.Select(static d => d.Documento.Id).Should().BeEquivalentTo(cenario.IdsDaHabilitacao());
        Situacao(resultado, cenario.ExigidoNaHabilitacao).Should().Be(SituacaoDoDocumento.DependeDeFasePosterior);
    }

    [Fact(DisplayName = "As dependências não citam o dado que só um documento do recurso usa")]
    public void Habilitacao_DependenciasSemODadoDoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        AvaliacaoDaInscricao.Dependencias(cenario.DaHabilitacao()).Dados.Should().Equal(BaixaRenda);
    }

    [Fact(DisplayName = "O comprovante da habilitação não mostra o documento do recurso")]
    public void Comprovante_SemODocumentoDoRecurso()
    {
        Cenario cenario = Cenario.Montar();

        IReadOnlyList<DocumentoDoComprovante> comprovante =
            DocumentosDoComprovante.Compor(AvaliarDepoisDaInscricao(cenario.DaHabilitacao()).Documentos, []);

        comprovante.Select(static d => d.ExigenciaId).Should().BeEquivalentTo(cenario.IdsDaHabilitacao());
    }

    private static ResultadoDaAvaliacaoDaInscricao AvaliarDepoisDaInscricao(ConfiguracaoAvaliavel configuracao) =>
        Avaliar(configuracao, [], naFaseDaInscricao: false);

    private sealed record Cenario(
        ConfiguracaoAvaliavel Configuracao, DocumentoExigido ExigidoNaHabilitacao, DocumentoExigido ExigidoNoRecurso,
        DocumentoExigido[] GrupoDaHabilitacao, DocumentoExigido[] GrupoDoRecurso)
    {
        internal IEnumerable<Guid> IdsDaHabilitacao() => [ExigidoNaHabilitacao.Id, .. GrupoDaHabilitacao.Select(static d => d.Id)];

        internal IEnumerable<Guid> IdsDoRecurso() => [ExigidoNoRecurso.Id, .. GrupoDoRecurso.Select(static d => d.Id)];

        internal ConfiguracaoAvaliavel DaInscricao() => Avaliando(FormularioDeTeste.FormularioDaInscricao);

        internal ConfiguracaoAvaliavel DaHabilitacao() => Avaliando(Habilitacao);

        internal ConfiguracaoAvaliavel DoRecurso() => Avaliando(Recurso);

        private ConfiguracaoAvaliavel Avaliando(CodigoDoFormulario codigo) =>
            Configuracao with { FormulariosAvaliados = [Configuracao.Formularios.Single(f => f.Codigo == codigo)] };

        internal static Cenario Montar()
        {
            DocumentoExigido naHabilitacao = Exigencia(Habilitacao, BaixaRenda);
            DocumentoExigido noRecurso = Exigencia(Recurso, PediuFator);
            DocumentoExigido[] daHabilitacao = [Exigencia(Habilitacao), Exigencia(Habilitacao)];
            DocumentoExigido[] doRecurso = [Exigencia(Recurso), Exigencia(Recurso)];
            List<RegraDeComprovacao> regras =
            [
                RegraDeComprovacao.CriarRegraDeDocumento(naHabilitacao, 0).Value!,
                RegraDeComprovacao.CriarRegraDeDocumento(noRecurso, 1).Value!,
                UmDosDois(2, daHabilitacao),
                UmDosDois(3, doRecurso),
            ];

            return new Cenario(ConfiguracaoCom(regras), naHabilitacao, noRecurso, daHabilitacao, doRecurso);
        }
    }

    private static ConfiguracaoAvaliavel ConfiguracaoCom(List<RegraDeComprovacao> regras)
    {
        FormularioProcesso inscricao = Formulario(PapelDoFormularioDeTeste.Inscricao, FaseDaInscricao);
        FormularioProcesso habilitacao = Formulario(PapelDoFormularioDeTeste.Habilitacao, FaseDaHabilitacao);

        return new ConfiguracaoAvaliavel(
            DefinicaoDoFormularioDaHabilitacao(),
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
            RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(regras),
            [Campo(BaixaRenda).Em(habilitacao), Campo(PediuFator).Em(habilitacao)], [], [],
            [FaseDaInscricao, FaseDaHabilitacao], [inscricao, habilitacao, FormularioDoRecurso()])
        {
            FormulariosAvaliados = [habilitacao],
            FormulariosDeRecurso = new HashSet<CodigoDoFormulario> { Recurso },
        };
    }

    private static FormularioProcesso FormularioDoRecurso() =>
        FormularioProcesso.Criar(
            new FormularioDeclarado(Recurso, FaseDaHabilitacao.Id, Obrigatorio: false), CronogramaDoProcesso.Do([FaseDaHabilitacao]), null,
            [PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 0, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!]).Value!;

    private static DefinicaoFormulario DefinicaoDoFormularioDaHabilitacao() =>
        new(
            [new DefinicaoPagina(
                DefinicaoDoProcesso.CodigoDaPagina(Habilitacao, Secao), null,
                [new DefinicaoItem(BaixaRenda, null, Obrigatoriedade.Sempre, []), new DefinicaoItem(PediuFator, null, Obrigatoriedade.Sempre, [])])],
            [],
            []);

    private static RegraDeComprovacao UmDosDois(int ordem, DocumentoExigido[] documentos) =>
        RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), ordem, [],
            [.. documentos.Select(static (d, posicao) => RegraDeComprovacao.CriarRegraDeDocumento(d, posicao).Value!)]).Value!;

    /// <summary>Geral, ou condicionada à resposta afirmativa de <paramref name="dado"/>.</summary>
    private static DocumentoExigido Exigencia(CodigoDoFormulario formulario, string? dado = null) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COMPROVANTE", "Comprovante", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(FaseDaHabilitacao.Id, null, formulario))
            .ComAplicabilidade(Aplicavel(dado))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    private static AplicabilidadeDaExigencia Aplicavel(string? dado) => dado is null
        ? new(Aplicabilidade.Geral, [])
        : new(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]);
}
