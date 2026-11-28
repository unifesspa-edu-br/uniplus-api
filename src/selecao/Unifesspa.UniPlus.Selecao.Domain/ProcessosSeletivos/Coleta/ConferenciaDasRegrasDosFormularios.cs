namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// Exibição, obrigatoriedade, opções e condição de termo de um campo, de uma página ou de um termo só citam
/// fatos conhecidos no formulário dono, e o conjunto das dependências é acíclico (UNI-REQ-0145,
/// UNI-REQ-0077, UNI-REQ-0086). O campo de grupo repetível só é citado dentro do próprio grupo. Como o
/// formulário facultativo não é fonte de ninguém e dois obrigatórios da mesma fase não se alcançam, dois
/// formulários não dependem um do outro em círculo (UNI-REQ-0144): a citação cruzada é fato desconhecido
/// nos dois lados. O dado de integração externa é recusado em regra de formulário, antes de qualquer outra causa (UNI-REQ-0089), e o que vem de outro formulário só vale se todas as versões publicadas o coletaram. Cada citação recebe, no máximo, uma recusa, que aponta o campo da condição pelo caminho, sem repetir o dado no texto; o ciclo é uma causa por formulário e corta só a citação que depende de dado derivado.
/// </summary>
public static class ConferenciaDasRegrasDosFormularios
{
    public static IReadOnlyList<FieldError> Conferir(ConhecimentoDosFatos conhecimento)
    {
        ArgumentNullException.ThrowIfNull(conhecimento);

        return [.. conhecimento.Origem.NaOrdemDeOrigem("formularios", conhecimento.Coletas.Count)
            .SelectMany(posicao => CausasDoFormulario(conhecimento, conhecimento.Coletas[posicao], $"formularios[{posicao}]"))];
    }

    private static IEnumerable<FieldError> CausasDoFormulario(ConhecimentoDosFatos conhecimento, ColetaDoFormulario coleta, string formulario)
    {
        Dictionary<string, IReadOnlyCollection<string>> dependencias = DependenciasParaOCiclo(conhecimento, coleta);
        HashSet<string> doCiclo = FatosQueAlcancamCiclo(dependencias);
        IReadOnlyList<string>? ciclo = GrafoDeFatos.DetectarCiclo(dependencias);
        IEnumerable<FieldError> citacoes = conhecimento.Cronograma.FirstOrDefault(fase => fase.Id == coleta.Formulario.FaseId) is { } fase
            ? CausasDasCitacoes(ContextoDe(conhecimento, coleta, new PontoDeUso(fase, coleta.Formulario), doCiclo), formulario)
            : [];

        return ciclo is null
            ? citacoes
            : [.. citacoes, new FieldError(formulario, new DomainError(
                GrafoFormularioErrorCodes.GrafoComCiclo, $"As regras dos campos do formulário formam um ciclo: {string.Join(" → ", ciclo)}."))];
    }

    private static ContextoDaConferencia ContextoDe(ConhecimentoDosFatos conhecimento, ColetaDoFormulario coleta, PontoDeUso ponto, HashSet<string> doCiclo) =>
        new(
            conhecimento,
            coleta,
            ponto,
            GrafoDoFormulario.Dependencias(coleta.Itens, conhecimento.ConhecidosAntesDoFormulario(ponto), conhecimento.Catalogo.DependenciasDosDerivados),
            doCiclo);

    private static IEnumerable<FieldError> CausasDasCitacoes(ContextoDaConferencia contexto, string formulario) =>
        contexto.Coleta.Regras.SelectMany(regra => regra.Citacoes
            .Select(citacao => CausaDaCitacao(contexto, regra, citacao, formulario)).OfType<FieldError>());

    private static FieldError? CausaDaCitacao(ContextoDaConferencia contexto, RegraDoFormulario regra, CitacaoDaRegra citacao, string formulario) =>
        RecusaDaCitacao(contexto, regra, citacao.Fato) is { } recusa
            ? new FieldError($"{formulario}.{regra.Caminho}.{citacao.Posicao}", recusa, Origem: citacao.Fato)
            : null;

    private static DomainError? RecusaDaCitacao(ContextoDaConferencia contexto, RegraDoFormulario regra, string fato)
    {
        if (contexto.Conhecimento.Catalogo.FatosDeIntegracao.Contains(fato))
        {
            return new DomainError(GrafoFormularioErrorCodes.CitaFatoDeIntegracao, "A regra cita dado de integração externa, que não vale em regra de formulário.");
        }

        ConhecimentoDoFatoNoPonto noPonto = contexto.Conhecimento.NoPonto(fato, contexto.Ponto);
        return contexto.DoCiclo.Contains(fato) && noPonto == ConhecimentoDoFatoNoPonto.DependenciaDesconhecida
            ? null
            : RecusaDoConhecimento(contexto, regra, fato, noPonto) ?? RecusaDoGrupo(contexto, regra, fato) ?? RecusaDaVersaoPublicada(contexto, fato);
    }

    private static DomainError? RecusaDoConhecimento(ContextoDaConferencia contexto, RegraDoFormulario regra, string fato, ConhecimentoDoFatoNoPonto noPonto)
    {
        if (noPonto == ConhecimentoDoFatoNoPonto.ConhecidoEmFasePosterior || EmOrdemPosterior(contexto, regra, fato))
        {
            return new DomainError(GrafoFormularioErrorCodes.CitaFatoPosterior, "A regra cita dado que só é conhecido depois dela: numa fase posterior ou mais adiante no formulário.");
        }

        return noPonto == ConhecimentoDoFatoNoPonto.Conhecido
            ? null
            : new DomainError(GrafoFormularioErrorCodes.CitaFatoNaoConhecido, "A regra cita dado que não é conhecido no formulário.");
    }

    private static bool EmOrdemPosterior(ContextoDaConferencia contexto, RegraDoFormulario regra, string fato) =>
        IrmaoDoCampo(contexto.Coleta, regra, fato) is { } irmao
            ? irmao.Ordem >= regra.OrdemNoGrupo
            : contexto.Ordem.Conferir(fato, regra.Posicao) == RecusaDeCitacao.FatoPosterior;

    private static ItemDoGrafo? IrmaoDoCampo(ColetaDoFormulario coleta, RegraDoFormulario regra, string fato) =>
        regra.GrupoProprio is null
            ? null
            : coleta.Grupos.FirstOrDefault(grupo => string.Equals(grupo.Codigo, regra.GrupoProprio, StringComparison.Ordinal))
                ?.Subitens.FirstOrDefault(campo => string.Equals(campo.FatoCodigo, fato, StringComparison.Ordinal));

    private static DomainError? RecusaDoGrupo(ContextoDaConferencia contexto, RegraDoFormulario regra, string fato) =>
        contexto.Conhecimento.GrupoDoCampo(fato) is { } grupo && !string.Equals(grupo, regra.GrupoProprio, StringComparison.Ordinal)
            ? new DomainError(GrafoFormularioErrorCodes.CitaFatoDeMembroForaDoGrupo, "A regra cita campo de grupo repetível fora do próprio grupo.")
            : null;

    private static DomainError? RecusaDaVersaoPublicada(ContextoDaConferencia contexto, string fato) =>
        contexto.Conhecimento.NaoGarantidoNasVersoesPublicadas(fato, contexto.Coleta.Formulario.Codigo) is null
            ? null
            : contexto.Conhecimento.Publicadas.Falha ?? new DomainError(
                RetificacaoErrorCodes.FatoAusenteDeVersaoPublicada,
                "O dado citado pela regra vem de outro formulário, que não o coletou em todas as versões publicadas do edital: quem preencheu esse formulário numa versão anterior não o informou.");

    private sealed record ContextoDaConferencia(
        ConhecimentoDosFatos Conhecimento, ColetaDoFormulario Coleta, PontoDeUso Ponto, DependenciasDoFormulario Ordem, HashSet<string> DoCiclo);

    private static HashSet<string> FatosQueAlcancamCiclo(Dictionary<string, IReadOnlyCollection<string>> dependencias) =>
        [.. dependencias.Keys.Where(fato => GrafoDeFatos.DetectarCiclo(DoSubgrafo(dependencias, fato)) is not null)];

    private static Dictionary<string, IReadOnlyCollection<string>> DoSubgrafo(Dictionary<string, IReadOnlyCollection<string>> dependencias, string origem)
    {
        Dictionary<string, IReadOnlyCollection<string>> alcancado = new(StringComparer.Ordinal);
        Stack<string> pendentes = new([origem]);
        while (pendentes.TryPop(out string? fato))
        {
            if (dependencias.TryGetValue(fato, out IReadOnlyCollection<string>? citados) && alcancado.TryAdd(fato, citados))
            {
                citados.ToList().ForEach(pendentes.Push);
            }
        }

        return alcancado;
    }

    /// <summary>
    /// As dependências entre os fatos que as regras do formulário alcançam: o que cada campo cita e, a partir
    /// do que é citado, as dependências dos derivados, que também entram no ciclo.
    /// </summary>
    private static Dictionary<string, IReadOnlyCollection<string>> DependenciasParaOCiclo(ConhecimentoDosFatos conhecimento, ColetaDoFormulario coleta)
    {
        Dictionary<string, IReadOnlyCollection<string>> dependencias = new(StringComparer.Ordinal);
        foreach ((ItemDoGrafo campo, IEnumerable<string> daExibicao) in CamposComAExibicaoQueOsLibera(coleta))
        {
            dependencias.TryAdd(campo.FatoCodigo, [.. campo.FatosCitados, .. daExibicao]);
        }

        Queue<string> citados = new(coleta.Regras.SelectMany(static regra => regra.FatosCitados));
        while (citados.TryDequeue(out string? fato))
        {
            AcrescentarDerivado(conhecimento.Catalogo, fato, dependencias, citados);
        }

        return dependencias;
    }

    /// <summary>
    /// Cada campo com os fatos de que a exibição dele depende: a da seção dele e, no campo de grupo repetível,
    /// também a do grupo e a da seção do grupo. O campo só é respondido depois de aparecer.
    /// </summary>
    private static IEnumerable<(ItemDoGrafo Campo, IEnumerable<string> DaExibicao)> CamposComAExibicaoQueOsLibera(ColetaDoFormulario coleta) =>
    [
        .. coleta.Itens.Select(item => (item, FatosDaSecao(coleta, item.PaginaCodigo))),
        .. coleta.Grupos.SelectMany(grupo => grupo.Subitens.Select(campo =>
            (campo, grupo.FatosCitados.Concat(FatosDaSecao(coleta, grupo.PaginaCodigo)).Concat(FatosDaSecao(coleta, campo.PaginaCodigo))))),
    ];

    private static IEnumerable<string> FatosDaSecao(ColetaDoFormulario coleta, string? codigoDaSecao) =>
        coleta.Secoes.Where(secao => string.Equals(secao.Codigo, codigoDaSecao, StringComparison.Ordinal)).SelectMany(static secao => secao.FatosCitados);

    private static void AcrescentarDerivado(
        CatalogoDosFatosCitados catalogo, string fato, Dictionary<string, IReadOnlyCollection<string>> dependencias, Queue<string> citados)
    {
        if (dependencias.ContainsKey(fato) || !catalogo.DependenciasDosDerivados.TryGetValue(fato, out IReadOnlyCollection<string>? doDerivado))
        {
            return;
        }

        dependencias[fato] = doDerivado;
        foreach (string dependencia in doDerivado)
        {
            citados.Enqueue(dependencia);
        }
    }
}
