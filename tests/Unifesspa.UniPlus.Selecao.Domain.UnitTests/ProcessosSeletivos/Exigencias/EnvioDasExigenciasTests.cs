namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.CenariosDeComprovacao;

/// <summary>A exigência que usa o arquivo enviado em outra tem o que foi apresentado na exigência indicada.</summary>
public sealed class EnvioDasExigenciasTests
{
    private const string Condicao = "condicao_da_dependente";

    [Fact(DisplayName = "A exigência que não indica outra recebe o próprio arquivo")]
    public void QueRecebeOArquivoDe_SemIndicacao_EAPropria()
    {
        DocumentoExigido exigencia = Exigencia("exigencia_origem");

        EnvioDasExigencias.QueRecebeOArquivoDe([exigencia], exigencia).Should().BeSameAs(exigencia);
    }

    [Fact(DisplayName = "Mais de uma exigência usa o arquivo enviado na mesma indicada")]
    public void QueRecebeOArquivoDe_DuasDependentes_EAIndicada()
    {
        DocumentoExigido origem = Exigencia("exigencia_origem");
        DocumentoExigido primeira = Exigencia("primeira_dependente", envio: "exigencia_origem");
        DocumentoExigido segunda = Exigencia("segunda_dependente", envio: "exigencia_origem");
        DocumentoExigido[] exigencias = [primeira, origem, segunda];
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviadas = Apresenta(origem);

        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> resultado = EnvioDasExigencias.ApresentacoesDeCadaExigencia(exigencias, enviadas);

        EnvioDasExigencias.QueRecebeOArquivoDe(exigencias, primeira).Should().BeSameAs(origem);
        EnvioDasExigencias.QueRecebeOArquivoDe(exigencias, segunda).Should().BeSameAs(origem);
        resultado[primeira.Id].Should().Equal(enviadas[origem.Id]);
        resultado[segunda.Id].Should().Equal(enviadas[origem.Id]);
    }

    [Fact(DisplayName = "A indicada que não está na lista deixa a exigência com o próprio envio, sem erro")]
    public void Indicada_ForaDaLista_DevolveAPropria()
    {
        DocumentoExigido dependente = Exigencia("exigencia_dependente", envio: "exigencia_fora_da_lista");
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviadas = Apresenta(dependente);

        EnvioDasExigencias.QueRecebeOArquivoDe([dependente], dependente).Should().BeSameAs(dependente);
        EnvioDasExigencias.ApresentacoesDeCadaExigencia([dependente], enviadas)[dependente.Id].Should().Equal(enviadas[dependente.Id]);
    }

    [Fact(DisplayName = "A dependente tem só o enviado na indicada, com a identificação de cada apresentação")]
    public void Apresentacoes_ComEnvioProprio_FicamSoAsDaIndicada()
    {
        DocumentoExigido origem = Exigencia("exigencia_origem");
        DocumentoExigido dependente = Exigencia("exigencia_dependente", envio: "exigencia_origem");
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviadas = ApresentacoesComIdentificacao(origem, "2026-11", "2026-12");
        enviadas[dependente.Id] = [new ApresentacaoDocumento(Guid.CreateVersion7(), "2026-10")];
        ApresentacaoDocumento[] propria = [.. enviadas[dependente.Id]];

        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> resultado =
            EnvioDasExigencias.ApresentacoesDeCadaExigencia([dependente, origem], enviadas);

        resultado[dependente.Id].Should().Equal(enviadas[origem.Id]);
        resultado[origem.Id].Should().Equal(enviadas[origem.Id]);
        enviadas[dependente.Id].Should().Equal(propria);
    }

    [Fact(DisplayName = "Sem arquivo na indicada, a dependente fica sem nenhum, mesmo com envio próprio")]
    public void Apresentacoes_SemArquivoNaIndicada_DependenteFicaSemArquivo()
    {
        DocumentoExigido origem = Exigencia("exigencia_origem");
        DocumentoExigido dependente = Exigencia("exigencia_dependente", envio: "exigencia_origem");

        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> resultado =
            EnvioDasExigencias.ApresentacoesDeCadaExigencia([origem, dependente], Apresenta(dependente));

        resultado[dependente.Id].Should().BeEmpty();
    }

    [Fact(DisplayName = "A exigência que recebe o próprio envio mantém o que foi apresentado em cada ocorrência")]
    public void Apresentacoes_SemIndicacao_MantemAsOcorrencias()
    {
        DocumentoExigido repetida = Exigencia("exigencia_repetida");
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviadas = new()
        {
            [repetida.Id] =
            [
                new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: "membro_1"),
                new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: "membro_2"),
            ],
        };

        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> resultado =
            EnvioDasExigencias.ApresentacoesDeCadaExigencia([repetida], enviadas);

        resultado[repetida.Id].Should().Equal(enviadas[repetida.Id]);
    }

    [Theory(DisplayName = "O arquivo da indicada só conta quando as condições da própria exigência valem para a pessoa")]
    [InlineData(true, true, SituacaoDaComprovacao.Cumprida)]
    [InlineData(false, true, SituacaoDaComprovacao.NaoExigida)]
    [InlineData(true, false, SituacaoDaComprovacao.PendenteDeComprovacao)]
    public void Avaliacao_ComArquivoDaIndicada_SegueAsCondicoesDaDependente(
        bool condicaoVale, bool origemTemArquivo, SituacaoDaComprovacao esperada)
    {
        DocumentoExigido origem = Exigencia("exigencia_origem");
        DocumentoExigido dependente = Exigencia("exigencia_dependente", envio: "exigencia_origem", condicao: Condicao);
        RegraDeComprovacao regra = RegraDeComprovacao.CriarRegraDeDocumento(dependente, 0).Value!;

        ResultadoDaComprovacao resultado = Resolver(
            Regras(regra), Dados(Condicao, condicaoVale),
            EnvioDasExigencias.ApresentacoesDeCadaExigencia([origem, dependente], origemTemArquivo ? Apresenta(origem) : [])).Value!;

        resultado.SituacoesPorRegra[regra.Id].Should().Be(esperada);
    }

    private static DocumentoExigido Exigencia(string chave, string? envio = null, string? condicao = null) => DocumentoExigido.Criar(
        ChaveLocal.Criar(chave).Value!,
        new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "COD", "Nome", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(FaseId, null, FormularioDeTeste.FormularioDaInscricao),
            condicao is null ? new(Aplicabilidade.Geral, []) : new(Aplicabilidade.Condicional, [QuandoVerdadeiro(condicao)]),
            new IndeferimentoDoDocumento(true, null, []),
            new RequisitosDoDocumento(Qualquer, null, null, null),
            DadosComprovados: null,
            ExigenciaDeEnvioChave: envio is null ? null : ChaveLocal.Criar(envio).Value!)).Value!;

    private static CondicaoGatilho QuandoVerdadeiro(string dado) =>
        CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
}
