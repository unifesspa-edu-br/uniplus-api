namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Errors;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Copia as derivações que o modelo cita, direta ou transitivamente. O que o processo já deriva fica como
/// está; o que não deriva recebe as regras padrão do catálogo, salvo o derivado sem regra padrão, que o
/// processo precisa configurar antes. A modalidade do candidato e a opção pelas cotas da lei vêm da oferta
/// de vagas e nunca são copiadas: quando a cópia as cita, o que elas citam é que recebe as regras padrão.
/// A configuração existente nunca é trocada.
/// </summary>
internal sealed class SelecaoDasDerivacoesDoModelo(
    ProcessoSeletivo processo,
    ContextoDoCatalogo contexto,
    IDadoCandidatoReader dadoCandidatoReader,
    RelatorioDaAplicacaoDoModelo relatorio)
{
    // Mantém o que o processo grava e o que a oferta deriva. A regra do sistema que as derivações efetivas
    // suprem enquanto o processo não grava outra é copiada como as demais: a cópia não pode depender de a
    // oferta continuar com cota da lei.
    private readonly Dictionary<string, ConfiguracaoDerivacaoDado> _derivados = DerivadosDoProcesso(processo);

    /// <summary>As derivações a copiar para o processo e as recusas do que o processo precisa configurar antes.</summary>
    public async Task<DerivacoesEscolhidas> EscolherAsync(string[] citados, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao =
            await dadoCandidatoReader.ListarRegrasPadraoAsync(cancellationToken).ConfigureAwait(false);
        List<Visita> visitas = [.. Visitas(citados, regrasPadrao)];

        return new DerivacoesEscolhidas(
            [.. visitas.Select(static v => v.Copiada).OfType<ConfiguracaoDerivacaoInput>()],
            [.. visitas.Select(static v => v.Recusa).OfType<FieldError>()],
            [.. visitas.Select(static v => v.CodigoRecusado).OfType<string>()]);
    }

    /// <summary>
    /// A modalidade pode vir pela cópia ou pelas regras padrão que ela traz; sem distribuição de vagas, ela
    /// não tem de onde vir, e a recusa é devolvida.
    /// </summary>
    public FieldError? ConferirModalidade(string[] citados, List<ConfiguracaoDerivacaoInput> aCopiar)
    {
        IEnumerable<string> fechamento = citados.Concat(aCopiar
            .SelectMany(static d => d.Regras ?? []).SelectMany(static r => r.Quando ?? []).SelectMany(static c => c).Select(static c => c.Dado));
        return processo.DistribuicaoVagas.Count == 0
            && fechamento.Any(VocabularioDeDados.ComValoresDeModalidade(contexto.Dados.Values).Contem)
                ? new FieldError(PosicaoNoModelo.Campo, new DomainError(
                    AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas,
                    "O modelo cita a modalidade de concorrência, que depende da distribuição de vagas do processo; defina a distribuição de vagas antes."))
                : null;
    }

    /// <summary>Resolve as derivações a copiar contra o universo de dados da configuração final.</summary>
    public DerivacoesResolvidas Resolver(List<ConfiguracaoDerivacaoInput> aCopiar, IReadOnlySet<string> universo)
    {
        List<ResolucaoDaDerivacao> resolucoes = [.. aCopiar.Select(d => DerivacaoInformada.De(d).Resolver(contexto, universo))];
        List<FieldError> recusas = [.. ResolucaoDasDerivacoes.RecusasPorGrupo(
            resolucoes, (erro, i) => erro with { Field = PosicaoNoModelo.Campo, Origem = aCopiar[i].CodigoDado })];

        return new DerivacoesResolvidas([.. resolucoes.Select(static r => r.Configuracao).OfType<ConfiguracaoDerivacaoDado>()], recusas,
            [.. resolucoes.Select((r, i) => r.Configuracao is null ? aCopiar[i].CodigoDado : null).OfType<string>()],
            VinculosDeDados.Unir(resolucoes.Select(static r => r.Vinculos)));
    }

    private IEnumerable<Visita> Visitas(
        string[] citados, IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao)
    {
        HashSet<string> vistos = new(StringComparer.Ordinal);
        Queue<string> pendentes = new(citados.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        while (pendentes.TryDequeue(out string? codigo))
        {
            if (vistos.Add(codigo) && ExigeCalculo(codigo))
            {
                Visita visita = Visitar(codigo, regrasPadrao);
                visita.Dependencias.ToList().ForEach(pendentes.Enqueue);
                yield return visita;
            }
        }
    }

    private bool ExigeCalculo(string codigo) =>
        contexto.Dados.TryGetValue(codigo, out DadoCandidatoView? dado)
        && (VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.RegraDeDerivacao)
            || VinculoDeDado.Usa(dado.Binding, MecanismoDoVinculo.AtributoCandidato));

    private Visita Visitar(string codigo, IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao) =>
        _derivados.TryGetValue(codigo, out ConfiguracaoDerivacaoDado? derivado)
            ? Mantida(codigo, derivado)
            : DoCatalogo(codigo, regrasPadrao);

    private Visita Mantida(string codigo, ConfiguracaoDerivacaoDado derivado)
    {
        relatorio.Mantidas.Add(codigo);
        return new Visita(null, null, CalculadosPelaOfertaDeVagas.Dados.Contains(codigo) ? derivado.DadosCitados : [], null);
    }

    private Visita DoCatalogo(string codigo, IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao)
    {
        if (processo.OpcoesDeCurso.Numero == 1 && DerivadosDoSistema.CalculadosPorOpcaoDeCurso.Contains(codigo))
        {
            return Visita.Recusada(codigo, SegundaOpcaoNaoOferecida(codigo));
        }

        return DaOfertaOuDoCatalogo(codigo, regrasPadrao);
    }

    private Visita DaOfertaOuDoCatalogo(string codigo, IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao)
    {
        if (string.Equals(codigo, OpcaoPelasCotasDaLei.Dado, StringComparison.Ordinal))
        {
            return Visita.Recusada(codigo, CotaDaLeiNaoOfertada(codigo));
        }

        // A modalidade sem modalidade ofertada: a recusa é a da distribuição de vagas que falta.
        if (CalculadosPelaOfertaDeVagas.Dados.Contains(codigo))
        {
            return Visita.Ignorada;
        }

        return DoAtributoOuDaRegraPadrao(codigo, regrasPadrao);
    }

    private Visita DoAtributoOuDaRegraPadrao(string codigo, IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao) =>
        VinculoDeDado.Usa(contexto.Dados[codigo].Binding, MecanismoDoVinculo.AtributoCandidato)
            ? DoAtributo(codigo) : DaRegraPadrao(codigo, regrasPadrao);

    private Visita DoAtributo(string codigo) =>
        CatalogoDosDadosCitadosDoVivo.De(contexto.Dados.Values).ProcessoNaoCalcula(codigo)
            ? Visita.Recusada(codigo, AtributoSemCalculo(codigo))
            : new Visita(null, null, DerivadosDoSistema.Dependencias.GetValueOrDefault(codigo) ?? [], null);

    private Visita DaRegraPadrao(string codigo, IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>> regrasPadrao) =>
        regrasPadrao.TryGetValue(codigo, out IReadOnlyList<RegraDerivacao>? regras)
            ? Copiada(codigo, regras)
            : Visita.Recusada(codigo, DerivadoSemRegraPadrao(codigo));

    private Visita Copiada(string codigo, IReadOnlyList<RegraDerivacao> regras)
    {
        relatorio.Copiadas.Add(codigo);
        return new Visita(
            new ConfiguracaoDerivacaoInput(codigo, [.. regras.Select(static (r, ordem) => new RegraDerivacaoInput(ordem, Quando(r.Quando), r.Contribui))]),
            null,
            regras.SelectMany(static r => r.DadosCitados), null);
    }

    private FieldError CotaDaLeiNaoOfertada(string codigo) => Recusa(
        codigo,
        AplicacaoDeModeloErrorCodes.SemCotaDaLeiOfertada,
        $"O modelo cita {NomeDoDado(codigo, "a opção pelas cotas da lei", "a opção pelas cotas da lei")}, que só existe no processo que oferta cota da lei; oferte as cotas na distribuição de vagas antes.");

    private FieldError SegundaOpcaoNaoOferecida(string codigo) => Recusa(
        codigo,
        AplicacaoDeModeloErrorCodes.DerivadoSemRegra,
        $"O modelo cita {NomeDoDado(codigo, "dado calculado", "um dado calculado")}, que o processo não calcula: o processo oferece uma só opção de curso. Retire a citação ou habilite a segunda opção.");

    private FieldError AtributoSemCalculo(string codigo) => Recusa(
        codigo,
        AplicacaoDeModeloErrorCodes.DerivadoSemRegra,
        $"O modelo cita {NomeDoDado(codigo, "dado calculado", "um dado calculado")}, que o processo não calcula: o sistema não tem cálculo para ele. Retire a citação ou use outro dado.");

    private FieldError DerivadoSemRegraPadrao(string codigo) => Recusa(
        codigo,
        AplicacaoDeModeloErrorCodes.DerivadoSemRegra,
        $"O modelo cita {NomeDoDado(codigo, "dado calculado", "um dado calculado")}, que o processo ainda não calcula e que não tem regra padrão no catálogo de dados do candidato; cadastre a regra padrão dele no módulo Configuração, na seção \"Regras padrão\" do dado, e aplique o modelo de novo.");

    // O dado é nomeado como o catálogo o nomeia; o código fica em Origem, fora da mensagem. Sem o dado no
    // catálogo lido, o texto genérico dispensa o código.
    private string NomeDoDado(string codigo, string descricao, string semNome) =>
        contexto.Dados.TryGetValue(codigo, out DadoCandidatoView? dado) ? $"o dado '{dado.Nome}' ({descricao})" : semNome;

    private static Dictionary<string, ConfiguracaoDerivacaoDado> DerivadosDoProcesso(ProcessoSeletivo processo) =>
        processo.Declaracao().DerivacoesEfetivas()
            .Where(r => CalculadosPelaOfertaDeVagas.Dados.Contains(r.CodigoDado)
                || processo.RegrasDerivacao.Any(g => string.Equals(g.CodigoDado, r.CodigoDado, StringComparison.Ordinal)))
            .ToDictionary(static r => r.CodigoDado, StringComparer.Ordinal);

    private static FieldError Recusa(string codigo, string codigoDoErro, string mensagem) =>
        new(PosicaoNoModelo.Campo, new DomainError(codigoDoErro, mensagem), Origem: codigo);

    // O predicado da regra padrão na forma da entrada de derivação; a regra incondicional não tem condição.
    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>>? Quando(PredicadoDnf quando) =>
        EntradaDeRegras.ParaEntrada(quando) is { Count: > 0 } clausulas ? clausulas : null;

    // O que a visita a um derivado citado decidiu: copiá-lo do catálogo, recusá-lo, ou só seguir para os
    // derivados que ele cita.
    private sealed record Visita(ConfiguracaoDerivacaoInput? Copiada, FieldError? Recusa, IEnumerable<string> Dependencias, string? CodigoRecusado)
    {
        public static Visita Ignorada { get; } = new(null, null, [], null);

        public static Visita Recusada(string codigo, FieldError recusa) => new(null, recusa, [], codigo);
    }
}

/// <summary>As derivações a copiar do catálogo e as recusas das que o processo precisa configurar antes.</summary>
internal sealed record DerivacoesEscolhidas(List<ConfiguracaoDerivacaoInput> ACopiar, List<FieldError> Recusas, List<string> CodigosRecusados);

/// <summary>As derivações resolvidas contra o universo de dados e as recusas das que não resolvem.</summary>
internal sealed record DerivacoesResolvidas(List<ConfiguracaoDerivacaoDado> Derivacoes, List<FieldError> Recusas, List<string> CodigosRecusados, VinculosDeDados Vinculos);
