namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo conforme, em qualquer das duas transições que congelam, ao qual se aplica o defeito característico de cada
/// assunto da conferência, pelo nome do assunto. O defeito de um assunto não toca o dos outros. O defeito de cadastro vale nas
/// duas transições, porque o cadastro é lido de novo em cada uma; o da declaração só na publicação, porque o processo publicado
/// não se edita.
/// </summary>
internal sealed class CenarioDeCongelamentoPorAssunto
{
    private const string Algoritmo = "canonical-json/sha256@v1";
    private const string TransicaoDePublicar = "Publicar";

    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Bytes = Encoding.UTF8.GetBytes(new JsonObject { ["status"] = "ok" }.ToJsonString());
    private static readonly string Hash = new('a', 64);
    private static readonly DadosEdital DadosDoEdital = DadosEdital.Criar(
        "001/2026",
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
        new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)),
        Guid.CreateVersion7()).Value!;

    private readonly ProcessoSeletivo _processo;
    private readonly bool _naPublicacao;
    private readonly Func<ConfiguracaoDeclarada, CadastrosDaConfiguracao, Result<VersaoConfiguracao>> _transicao;
    private readonly CadastrosComDefeitoBuilder _cadastros;
    private readonly List<Func<ConfiguracaoLidaBuilder, ConfiguracaoLidaBuilder>> _leitura = [];
    private Aplicabilidade _aplicabilidadeDaExigencia = Aplicabilidade.Geral;
    private string? _consequenciaDaExigencia;

    private CenarioDeCongelamentoPorAssunto(
        ProcessoSeletivo processo,
        Func<ConfiguracaoDeclarada, CadastrosDaConfiguracao, Result<VersaoConfiguracao>> transicao,
        bool naPublicacao)
    {
        _processo = processo;
        _transicao = transicao;
        _naPublicacao = naPublicacao;
        _cadastros = CadastrosComDefeitoBuilder.Para(processo);
    }

    /// <summary>O nome de cada assunto que o cenário sabe quebrar: tem de ser os mesmos da conferência.</summary>
    internal static IEnumerable<string> AssuntosQueSabeQuebrar => Defeitos.Keys;

    /// <summary>Os assuntos sem defeito possível aqui: a origem dos candidatos é fixada na criação, e este cenário é de inscrição própria.</summary>
    internal static IReadOnlyList<string> AssuntosSoDoResultadoImportado { get; } = [NomeDoAssunto.ImportacaoDoResultado];

    internal static IEnumerable<string> AssuntosQueQuebraNaTransicao(string transicao) =>
        transicao == TransicaoDePublicar ? Defeitos.Keys : Defeitos.Where(static defeito => defeito.Value.NosCadastros is not null).Select(static defeito => defeito.Key);

    internal static CenarioDeCongelamentoPorAssunto Para(string transicao)
    {
        ProcessoSeletivo processo = ProcessoParaCongelarPorAssunto.Criar();

        return transicao == TransicaoDePublicar
            ? new(processo, (declaracao, cadastros) => processo.Publicar(Cenario(), declaracao, cadastros), naPublicacao: true)
            : Retificando(processo);
    }

    internal Result<VersaoConfiguracao> Congelar(IReadOnlySet<string> assuntosComDefeito)
    {
        Quebrar(assuntosComDefeito);

        return _transicao(Declaracao(), _cadastros.Montar());
    }

    internal void Quebrar(IReadOnlySet<string> assuntos)
    {
        foreach (string assunto in assuntos)
        {
            Defeito defeito = Defeitos[assunto];
            defeito.NosCadastros?.Invoke(_cadastros, _naPublicacao ? 1 : 2);
            if (_naPublicacao)
            {
                defeito.NaDeclaracao?.Invoke(this);
            }
            else if (defeito.NosCadastros is null)
            {
                throw new InvalidOperationException($"O assunto {assunto} só tem defeito na declaração, que a retificação não edita.");
            }
        }
    }

    internal IReadOnlyList<ItemConformidade> Painel() =>
        ChecklistDeConformidade.AvaliarConformidade(Declaracao(), _cadastros.Montar());

    internal IReadOnlyList<(string Assunto, IReadOnlyList<FieldError> Causas)> CausasPorAssunto()
    {
        ContextoDaConferencia contexto = ContextoDaConferencia.De(Declaracao(), _cadastros.Montar());

        return [.. CausasQueImpedemCongelar.Assuntos.Select(assunto => (assunto.Nome, (IReadOnlyList<FieldError>)[.. assunto.Causas(contexto)]))];
    }

    internal IReadOnlyList<FieldError> CausasDaConferencia(IReadOnlySet<string> assuntosComDefeito)
    {
        Quebrar(assuntosComDefeito);

        return PonteiroNoDocumento.Converter(
            ConfiguracaoAptaACongelar.Conferir(_processo.Id, Declaracao(), _cadastros.Montar()).Errors, OrigemNoDocumento.Identidade);
    }

    private sealed record Defeito(Action<CadastrosComDefeitoBuilder, int>? NosCadastros = null, Action<CenarioDeCongelamentoPorAssunto>? NaDeclaracao = null);

    private static readonly Dictionary<string, Defeito> Defeitos = new(StringComparer.Ordinal)
    {
        [NomeDoAssunto.Identificacao] = new(
            static (cadastros, _) => cadastros.SemCalendarioVigente(),
            static c => c.NaLeitura(static lida => lida.SemNome().SemIdentificador().SemLocalidade().SemAlgoritmoDeContagem())),
        [NomeDoAssunto.Conformidade] = new(NaDeclaracao: static c => Gravar(c._processo.DefinirTaxaInscricao(null))),
        [NomeDoAssunto.Declaracoes] = new(NaDeclaracao: static c => c.NaLeitura(static lida => lida.ComFase(ProcessoParaCongelarPorAssunto.FaseComPeriodoInvertido()))),
        [NomeDoAssunto.ReferenciasDeRegra] = new(static (cadastros, _) => cadastros.SemARegra(RegraDeCalculoDaNota.ClassificacaoImportada.Codigo())),
        [NomeDoAssunto.Conjunto] = new(NaDeclaracao: static c => c.ComEtapaDeOrdemRepetida()),
        [NomeDoAssunto.Completude] = new(NaDeclaracao: static c => c.NaLeitura(static lida => lida.ComEtapa(ProcessoParaCongelarPorAssunto.EtapaDeProva("Prova sem fase", 60, null)))),
        [NomeDoAssunto.Recursos] = new(NaDeclaracao: static c => ProcessoParaCongelarPorAssunto.RegravarFaseDoRecurso(c._processo, static fase => fase.ComTiposDeDecisao(TipoMotivoDeDecisao.Classificacao))),
        [NomeDoAssunto.Bancas] = new(NaDeclaracao: static c => ProcessoParaCongelarPorAssunto.RegravarFaseDoRecurso(c._processo, static fase => fase.SemBancasExigidas())),
        [NomeDoAssunto.CorrecaoIndependente] = new(static (cadastros, _) => cadastros.ComUmCorretor()),
        [NomeDoAssunto.TiposDeAto] = new(static (cadastros, _) => cadastros
            .ComTipoDeAtoUnico(ProcessoParaCongelarPorAssunto.ResultadoClassificacao)
            .ComAtoDeResultadoSemPapel(ProcessoParaCongelarPorAssunto.AtoSemPapel)
            .ComTipoQueCongelaDeclaradoComoResultado(ProcessoParaCongelarPorAssunto.ResultadoClassificacao)),
        [NomeDoAssunto.Cascata] = new(NaDeclaracao: static c => ProcessoParaCongelarPorAssunto.ComModalidadeQueSegueACascataSemCascata(c._processo)),
        [NomeDoAssunto.PreenchimentoDasVagas] = new(NaDeclaracao: static c => c.ComPreenchimentoIncoerente()),
        [NomeDoAssunto.ConsequenciasDoDescumprimento] = new(NaDeclaracao: static c => c.ExigirDocumento(consequencia: "RETIRA_O_ACRESCIMO")),
        [NomeDoAssunto.CondicoesParaRegistrarConfiguracao] = new(NaDeclaracao: static c => c.ExigirDocumento(aplicabilidade: Aplicabilidade.Condicional)),
        [NomeDoAssunto.MotivosDeDecisao] = new(static (cadastros, versaoQueNasce) => cadastros.ComMotivoInativo(versaoQueNasce)),
        [NomeDoAssunto.Assinantes] = new(NaDeclaracao: static c => c.ComAssinantesRepetidos()),
        [NomeDoAssunto.ProvaPresencial] = new(NaDeclaracao: static c => c.NaLeitura(static lida => lida.SemProvaPresencial())),
    };

    private static void Gravar(Result gravacao) => gravacao.IsSuccess.Should().BeTrue(gravacao.Error?.Message);

    private static CenarioDeCongelamento Cenario() =>
        new() { Dados = DadosDoEdital, Documento = new DocumentoCongelado(Bytes, "1.1", Algoritmo, Hash), Relogio = new RelogioFixo(Agora) };

    private static CenarioDeCongelamentoPorAssunto Retificando(ProcessoSeletivo processo)
    {
        Result<VersaoConfiguracao> publicada = processo.Publicar(Cenario(), processo.Declaracao(), CadastrosComDefeitoBuilder.Para(processo).Montar());
        publicada.IsSuccess.Should().BeTrue(publicada.Error?.Message);

        return new(processo, (declaracao, cadastros) => processo.Retificar(Cenario(), declaracao, cadastros, publicada.Value!, "Correção do prazo"), naPublicacao: false);
    }

    private ConfiguracaoDeclarada Declaracao() => _leitura.Count == 0
        ? _processo.Declaracao()
        : _leitura.Aggregate(ConfiguracaoLidaBuilder.Do(_processo), static (lida, mudanca) => mudanca(lida)).Montar();

    private void NaLeitura(Func<ConfiguracaoLidaBuilder, ConfiguracaoLidaBuilder> mudanca) => _leitura.Add(mudanca);

    private void ComPreenchimentoIncoerente()
    {
        ConfiguracaoDistribuicaoVagas[] ofertas = [.. _processo.DistribuicaoVagas];
        Gravar(_processo.DefinirDistribuicaoVagas([ApoioDoPreenchimentoDasVagas.Oferta()], DadosDeModalidadeDeTeste.DoCatalogo));
        PreenchimentoDeclarado declarado = new(
            new(RegraDoCatalogoCitada.De(ApoioDoPreenchimentoDasVagas.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4))),
            new(RegraDoCatalogoCitada.De(ApoioDoPreenchimentoDasVagas.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 4))), null,
            ["AC", "PCD"], [new("AC", null), new("PCD", ["AC"]) ]);
        Gravar(_processo.DefinirPreenchimentoDasVagas(declarado));
        Gravar(_processo.DefinirDistribuicaoVagas(ofertas, DadosDeModalidadeDeTeste.DoCatalogo));
    }

    private void ComAssinantesRepetidos()
    {
        FaseCronograma fase = _processo.CronogramaFases[0];
        FaseCronograma comAssinantes = FaseReidratadaBuilder.De(fase).ComAssinantes("pessoa-ficticia", "pessoa-ficticia").Montar();
        NaLeitura(lida => lida.TrocandoFase(fase.Codigo, comAssinantes));
    }

    private void ComEtapaDeOrdemRepetida()
    {
        EtapaProcesso primeira = _processo.Etapas[0];
        EtapaProcesso repetida = ProcessoParaCongelarPorAssunto.EtapaDeProva("Outra prova", primeira.Ordem, primeira.FaseCodigo);

        NaLeitura(lida => lida.ComEtapa(repetida));
    }

    private void ExigirDocumento(Aplicabilidade? aplicabilidade = null, string? consequencia = null)
    {
        _aplicabilidadeDaExigencia = aplicabilidade ?? _aplicabilidadeDaExigencia;
        _consequenciaDaExigencia = consequencia ?? _consequenciaDaExigencia;
        ProcessoParaCongelarPorAssunto.ExigirDocumento(_processo, _aplicabilidadeDaExigencia, _consequenciaDaExigencia);
    }
}
