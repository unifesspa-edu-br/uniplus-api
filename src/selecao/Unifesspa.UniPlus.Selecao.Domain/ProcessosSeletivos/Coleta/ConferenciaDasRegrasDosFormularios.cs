namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// Exibição, obrigatoriedade, opções e condição de termo de um campo, de uma página ou de um termo só citam
/// dados conhecidos no formulário dono, e o conjunto das dependências é acíclico (UNI-REQ-0145,
/// UNI-REQ-0077, UNI-REQ-0086). O campo de grupo repetível só é citado dentro do próprio grupo. Como o
/// formulário facultativo não é fonte de ninguém e dois obrigatórios da mesma fase não se alcançam, dois
/// formulários não dependem um do outro em círculo (UNI-REQ-0144): a citação cruzada é dado desconhecido
/// nos dois lados. O dado de integração externa é recusado em regra de formulário, antes de qualquer outra causa (UNI-REQ-0089), e o que vem de outro formulário só vale se todas as versões publicadas o coletaram. Cada citação recebe, no máximo, uma recusa, que aponta o campo da condição pelo caminho, sem repetir o dado no texto; o ciclo é uma causa por formulário e corta só a citação que depende de dado derivado.
/// </summary>
public static class ConferenciaDasRegrasDosFormularios
{
    public static IReadOnlyList<FieldError> Conferir(ConhecimentoDosDados conhecimento)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);

        return [.. conhecimento.Origem.NaOrdemDeOrigem("formularios", conhecimento.Coletas.Count)
            .SelectMany(posicao => CausasDoFormulario(conhecimento, conhecimento.Coletas[posicao], MomentoDaConferencia.Publicacao,
                (regra, citacao) => $"formularios[{posicao}].{regra.Caminho}.{citacao.Posicao}", $"formularios[{posicao}]"))];
    }

    internal static IReadOnlyList<FieldError> DoFormulario(
        ConhecimentoDosDados conhecimento, FormularioProcesso formulario, MomentoDaConferencia momento)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(formulario);
        ArgumentNullException.ThrowIfNull(momento);
        ColetaDoFormulario coleta = conhecimento.Coletas.First(c => c.Formulario.Codigo == formulario.Codigo);
        return [.. CausasDoFormulario(conhecimento, coleta, momento, (regra, citacao) => $"{regra.Caminho}.{citacao.Posicao}", null)];
    }

    internal static IReadOnlyList<(RegraDoFormulario Regra, FieldError Recusa)> DasRegrasForaDaConfiguracao(
        ConhecimentoDosDados conhecimento, ColetaDoFormulario coleta, MomentoDaConferencia momento, IReadOnlyList<RegraDoFormulario> regras)
    {
        (_, ContextoDaConferencia? contexto) = PrepararConferencia(conhecimento, coleta, momento);
        return contexto is null ? [] : [.. regras.SelectMany(regra => regra.Citacoes
            .Select(citacao => CausaDaCitacao(contexto, regra, citacao, PosicoesEnviadas.CampoNaEntrada(regra.Caminho, citacao.Posicao)))
            .OfType<FieldError>().Select(recusa => (regra, recusa)))];
    }

    private static IEnumerable<FieldError> CausasDoFormulario(ConhecimentoDosDados conhecimento, ColetaDoFormulario coleta,
        MomentoDaConferencia momento, Func<RegraDoFormulario, CitacaoDaRegra, string?> caminho, string? campoDoFormulario)
    {
        (Dictionary<string, IReadOnlyCollection<string>> dependencias, ContextoDaConferencia? contexto) = PrepararConferencia(conhecimento, coleta, momento);
        IReadOnlyList<string>? ciclo = GrafoDeDados.DetectarCiclo(dependencias);
        IEnumerable<FieldError> citacoes = contexto is null ? [] : CausasDasCitacoes(contexto, caminho);
        return ciclo is null
            ? citacoes
            : [.. citacoes, new FieldError(campoDoFormulario, new DomainError(
                GrafoFormularioErrorCodes.GrafoComCiclo, $"As regras dos campos do formulário formam um ciclo: {string.Join(" → ", ciclo)}."))];
    }

    private static (Dictionary<string, IReadOnlyCollection<string>> Dependencias, ContextoDaConferencia? Contexto) PrepararConferencia(
        ConhecimentoDosDados conhecimento, ColetaDoFormulario coleta, MomentoDaConferencia momento)
    {
        Dictionary<string, IReadOnlyCollection<string>> dependencias = DependenciasParaOCiclo(conhecimento, coleta);
        HashSet<string> doCiclo = DadosQueAlcancamCiclo(dependencias);
        return (dependencias, ContextoDe(conhecimento, coleta, momento, doCiclo));
    }

    private static ContextoDaConferencia? ContextoDe(ConhecimentoDosDados conhecimento, ColetaDoFormulario coleta,
        MomentoDaConferencia momento, HashSet<string> doCiclo)
    {
        if (conhecimento.Cronograma.FirstOrDefault(fase => fase.Id == coleta.Formulario.FaseId) is { } fase)
        {
            PontoDeUso ponto = new(fase, coleta.Formulario);
            return new(conhecimento, coleta, dado => momento.AdiaFase ? conhecimento.NoPontoParaGravacao(dado, ponto) : conhecimento.NoPonto(dado, ponto),
                GrafoDoFormulario.Dependencias(coleta.Itens, conhecimento.ConhecidosAntesDoFormulario(ponto), conhecimento.Catalogo.DependenciasDosDerivados, coleta.Grupos), doCiclo);
        }
        return momento.AdiaFase
            ? new(conhecimento, coleta, dado => conhecimento.NoFormularioSemFase(dado, coleta.Formulario),
                GrafoDoFormulario.Dependencias(coleta.Itens, conhecimento.ConhecidosAntesDoFormularioSemFase(coleta.Formulario), conhecimento.Catalogo.DependenciasDosDerivados, coleta.Grupos), doCiclo)
            : null;
    }

    private static IEnumerable<FieldError> CausasDasCitacoes(ContextoDaConferencia contexto, Func<RegraDoFormulario, CitacaoDaRegra, string?> caminho) =>
        contexto.Coleta.Regras.SelectMany(regra => regra.Citacoes
            .Select(citacao => CausaDaCitacao(contexto, regra, citacao, caminho(regra, citacao))).OfType<FieldError>());

    private static FieldError? CausaDaCitacao(ContextoDaConferencia contexto, RegraDoFormulario regra, CitacaoDaRegra citacao, string? caminho) =>
        RecusaDaCitacao(contexto, regra, citacao.Dado) is { } recusa
            ? new FieldError(caminho, recusa, Origem: citacao.Dado)
            : null;

    internal static DomainError ComIdentificacao(DomainError recusa, string formulario, string? regra) =>
        new(recusa.Code, $"{recusa.Message} Formulário: {formulario}{(regra is null ? "." : $"; regra: {regra}.")}");

    private static DomainError? RecusaDaCitacao(ContextoDaConferencia contexto, RegraDoFormulario regra, string dado)
    {
        if (contexto.Conhecimento.Catalogo.DadosDeIntegracao.Contains(dado))
        {
            return new DomainError(GrafoFormularioErrorCodes.CitaDadoDeIntegracao, "A regra cita dado de integração externa, que não vale em regra de formulário.");
        }

        ConhecimentoDoDadoNoPonto noPonto = contexto.NoPonto(dado);
        if ((noPonto == ConhecimentoDoDadoNoPonto.Conhecido || contexto.DoCiclo.Contains(dado))
            && RecusaDoDerivadoDeMembro(contexto, regra, dado) is { } recusa) return recusa;
        return contexto.DoCiclo.Contains(dado) && noPonto == ConhecimentoDoDadoNoPonto.DependenciaDesconhecida
            ? null
            : RecusaDoConhecimento(contexto, regra, dado, noPonto) ?? RecusaDoGrupo(contexto, regra, dado) ?? RecusaDaVersaoPublicada(contexto, dado);
    }

    private static DomainError? RecusaDoDerivadoDeMembro(ContextoDaConferencia contexto, RegraDoFormulario regra, string dado)
    {
        string[] dependencias = [.. DerivadosDoSistema.DependenciasDoMembro(dado)];
        if (dependencias.SequenceEqual([dado], StringComparer.Ordinal)) return null;
        ItemDoGrafo? irmao = dependencias.Select(dependencia => IrmaoDoCampo(contexto.Coleta, regra, dependencia)).FirstOrDefault(static campo => campo is not null);
        if (irmao is not null) return NaoRespondidoAntes(irmao, regra) ? DadoPosterior() : null;
        return dependencias.Any(dependencia => contexto.Conhecimento.GrupoDoCampo(dependencia) is not null)
            ? DadoNaoConhecido()
            : null;
    }

    private static DomainError? RecusaDoConhecimento(ContextoDaConferencia contexto, RegraDoFormulario regra, string dado, ConhecimentoDoDadoNoPonto noPonto)
    {
        if (noPonto == ConhecimentoDoDadoNoPonto.ConhecidoEmFasePosterior || EmOrdemPosterior(contexto, regra, dado))
        {
            return DadoPosterior();
        }

        return noPonto == ConhecimentoDoDadoNoPonto.Conhecido
            ? null
            : DadoNaoConhecido();
    }

    private static DomainError DadoNaoConhecido() =>
        new(GrafoFormularioErrorCodes.CitaDadoNaoConhecido, "A regra cita dado que não é conhecido no formulário.");

    private static DomainError DadoPosterior() => new(GrafoFormularioErrorCodes.CitaDadoPosterior,
        "A regra cita dado que só é conhecido depois dela: numa fase posterior ou mais adiante no formulário.");

    private static bool EmOrdemPosterior(ContextoDaConferencia contexto, RegraDoFormulario regra, string dado) =>
        IrmaoDoCampo(contexto.Coleta, regra, dado) is { } irmao
            ? NaoRespondidoAntes(irmao, regra)
            : contexto.Ordem.Conferir(dado, regra.Posicao) == RecusaDeCitacao.DadoPosterior;

    private static bool NaoRespondidoAntes(ItemDoGrafo irmao, RegraDoFormulario regra) => irmao.Ordem >= regra.OrdemNoGrupo;

    private static ItemDoGrafo? IrmaoDoCampo(ColetaDoFormulario coleta, RegraDoFormulario regra, string dado)
    {
        if (regra.IndiceDoGrupo is not int indice || indice < 0 || indice >= coleta.Grupos.Count) return null;
        return coleta.Grupos[indice].Subitens.Where(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal))
            .MinBy(static campo => campo.Ordem);
    }

    private static DomainError? RecusaDoGrupo(ContextoDaConferencia contexto, RegraDoFormulario regra, string dado) =>
        contexto.Conhecimento.GrupoDoCampo(dado) is { } grupo && !string.Equals(grupo, regra.GrupoProprio, StringComparison.Ordinal)
            ? new DomainError(GrafoFormularioErrorCodes.CitaDadoDeMembroForaDoGrupo, "A regra cita campo de grupo repetível fora do próprio grupo.")
            : null;

    private static DomainError? RecusaDaVersaoPublicada(ContextoDaConferencia contexto, string dado) =>
        contexto.Conhecimento.NaoGarantidoNasVersoesPublicadas(dado, contexto.Coleta.Formulario.Codigo) is null
            ? null
            : contexto.Conhecimento.Publicadas.Falha ?? new DomainError(
                RetificacaoErrorCodes.DadoAusenteDeVersaoPublicada,
                "O dado citado pela regra vem de outro formulário, que não o coletou em todas as versões publicadas do edital: quem preencheu esse formulário numa versão anterior não o informou.");

    private sealed record ContextoDaConferencia(
        ConhecimentoDosDados Conhecimento, ColetaDoFormulario Coleta, Func<string, ConhecimentoDoDadoNoPonto> NoPonto, DependenciasDoFormulario Ordem, HashSet<string> DoCiclo);

    private static HashSet<string> DadosQueAlcancamCiclo(Dictionary<string, IReadOnlyCollection<string>> dependencias) =>
        [.. dependencias.Keys.Where(dado => GrafoDeDados.DetectarCiclo(DoSubgrafo(dependencias, dado)) is not null)];

    private static Dictionary<string, IReadOnlyCollection<string>> DoSubgrafo(Dictionary<string, IReadOnlyCollection<string>> dependencias, string origem)
    {
        Dictionary<string, IReadOnlyCollection<string>> alcancado = new(StringComparer.Ordinal);
        Stack<string> pendentes = new([origem]);
        while (pendentes.TryPop(out string? dado))
        {
            if (dependencias.TryGetValue(dado, out IReadOnlyCollection<string>? citados) && alcancado.TryAdd(dado, citados))
            {
                citados.ToList().ForEach(pendentes.Push);
            }
        }

        return alcancado;
    }

    /// <summary>
    /// As dependências entre os dados que as regras do formulário alcançam: o que cada campo cita e, a partir
    /// do que é citado, as dependências dos derivados, que também entram no ciclo.
    /// </summary>
    private static Dictionary<string, IReadOnlyCollection<string>> DependenciasParaOCiclo(ConhecimentoDosDados conhecimento, ColetaDoFormulario coleta)
    {
        Dictionary<string, IReadOnlyCollection<string>> dependencias = new(StringComparer.Ordinal);
        foreach ((ItemDoGrafo campo, IEnumerable<string> daExibicao) in CamposComAExibicaoQueOsLibera(coleta))
        {
            dependencias.TryAdd(campo.DadoCodigo, [.. campo.DadosCitados, .. daExibicao]);
        }

        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes = conhecimento.Catalogo.DependenciasDosDerivados;
        Queue<string> citados = new(coleta.Regras.SelectMany(static regra => regra.DadosCitados));
        if (ModalidadeCitaSegundaOpcao(conhecimento, coleta, derivacoes)) citados.Enqueue("MODALIDADE");
        AcrescentarDerivadosCitados(derivacoes, dependencias, citados);
        return dependencias;
    }

    private static void AcrescentarDerivadosCitados(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes,
        Dictionary<string, IReadOnlyCollection<string>> dependencias, Queue<string> citados)
    {
        while (citados.TryDequeue(out string? dado))
            AcrescentarDerivado(derivacoes, dado, dependencias, citados);
    }

    /// <summary>
    /// Cada campo com os dados de que a exibição dele depende: a da seção dele e, no campo de grupo repetível,
    /// também a do grupo e a da seção do grupo. O campo só é respondido depois de aparecer.
    /// </summary>
    private static IEnumerable<(ItemDoGrafo Campo, IEnumerable<string> DaExibicao)> CamposComAExibicaoQueOsLibera(ColetaDoFormulario coleta) =>
    [
        .. coleta.Itens.Select(item => (item, DadosDaSecao(coleta, item.PaginaCodigo))),
        .. coleta.Grupos.SelectMany(grupo => grupo.Subitens.Select(campo =>
            (campo, grupo.DadosCitados.Concat(DadosDaSecao(coleta, grupo.PaginaCodigo)).Concat(DadosDaSecao(coleta, campo.PaginaCodigo))))),
    ];

    private static IEnumerable<string> DadosDaSecao(ColetaDoFormulario coleta, string? codigoDaSecao) =>
        coleta.Secoes.Where(secao => string.Equals(secao.Codigo, codigoDaSecao, StringComparison.Ordinal)).SelectMany(static secao => secao.DadosCitados);

    private static bool ModalidadeCitaSegundaOpcao(ConhecimentoDosDados conhecimento, ColetaDoFormulario coleta,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes) =>
        conhecimento.Cronograma.Any(fase => fase.Id == coleta.Formulario.FaseId && fase.ColetaInscricao)
        && derivacoes.TryGetValue("MODALIDADE", out IReadOnlyCollection<string>? citados)
        && citados.Contains("MODALIDADE_SEGUNDA_OPCAO", StringComparer.Ordinal);

    private static void AcrescentarDerivado(
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> derivacoes, string dado, Dictionary<string, IReadOnlyCollection<string>> dependencias, Queue<string> citados)
    {
        if (dependencias.ContainsKey(dado) || !derivacoes.TryGetValue(dado, out IReadOnlyCollection<string>? doDerivado))
        {
            return;
        }

        dependencias[dado] = doDerivado;
        foreach (string dependencia in doDerivado)
        {
            citados.Enqueue(dependencia);
        }
    }
}
