namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Serializacao;
using Unifesspa.UniPlus.Regras.ValueObjects;

internal sealed record TermoLido(
    TermoExigidoInput Entrada,
    ExibicaoEObrigatoriedadeLidas Regras,
    IReadOnlyList<FieldError> RecusasDaForma)
{
    public bool CodigoAceito => RecusasDaForma.All(static recusa => recusa.Field != "codigo");
    public bool FormaAceita => RecusasDaForma.Count == 0;
}

/// <summary>Os termos e suas recusas lidos sem consulta externa.</summary>
internal sealed record TermosLidos(
    IReadOnlyList<TermoExigidoInput?> Entradas,
    IReadOnlyList<TermoLido?> Itens,
    IReadOnlyList<FieldError> Erros)
{
    public IReadOnlyList<ExibicaoEObrigatoriedade?> Regras => [.. Itens.Select(static termo => termo?.Regras.Completas)];

    public IReadOnlyList<VinculosDoCampo> VinculosPorTermo() =>
        [.. Itens.Select((termo, indice) => (regras: termo?.Regras, indice)).Where(static item => item.regras is not null)
            .Select(static item => new VinculosDoCampo($"termos[{item.indice}].{TermoExigidoInput.CaminhoDasRegras}",
                VinculosDeDados.De([], item.regras!.Condicoes.Select(static condicao => (condicao.Dado, condicao.Valor)))))];
}

/// <summary>
/// A escrita dos termos do formulário do processo, sem ler nem mudar o processo: a forma de cada
/// termo, sem I/O; depois a versão escolhida no catálogo de termos e as condições contra os dados
/// que o formulário conhece, os mesmos com que ele as avalia; e a unicidade de código e ordem.
/// </summary>
internal static class EscritaDosTermos
{
    private static readonly DomainError ObrigatoriedadeInvalida = new(
        TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida, "A obrigatoriedade é SEMPRE ou NUNCA, sem predicado, ou QUANDO, com predicado.");

    public static TermosLidos Ler(IReadOnlyList<TermoExigidoInput?> entradas)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        List<FieldError> erros = [];
        List<TermoLido?> itens = [];
        for (int i = 0; i < entradas.Count; i++)
        {
            itens.Add(LerForma(entradas[i], $"termos[{i}]", erros));
        }

        return new TermosLidos(entradas, itens, erros);
    }

    public static IReadOnlyList<TermoDeclarado?> DeclaradosComLacunas(TermosLidos lidos) =>
        [.. lidos.Itens.Select(static termo => termo is { CodigoAceito: true, Entrada.Ordem: { } ordem, Regras.Completas: { } regras }
            ? new TermoDeclarado(termo.Entrada.Codigo, ordem, regras.Exibicao, regras.Obrigatoriedade)
            : null)];

    public static IReadOnlyList<RegraNaoDeclarada> NaoDeclarados(TermosLidos lidos) =>
        [.. lidos.Itens.Select((termo, indice) => (termo, indice))
            .Where(static item => item.termo is not null && (!item.termo.CodigoAceito || item.termo.Entrada.Ordem is null || item.termo.Regras.Completas is null))
            .Select(static item => RegraNaoDeclarada.DoTermo(item.indice, item.termo!.Regras!.Exibicao, item.termo.Regras.PredicadoDaObrigatoriedade))];

    public static (List<TermoExigidoFormulario> Termos, List<FieldError> Erros) Resolver(
        TermosLidos lidos,
        ContextoDoCatalogo contexto,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes)
    {
        ArgumentNullException.ThrowIfNull(lidos);
        ArgumentNullException.ThrowIfNull(contexto);
        ArgumentNullException.ThrowIfNull(versoes);
        List<(TermoExigidoFormulario? Termo, List<FieldError> Erros)> resolvidos =
        [
            .. lidos.Itens.Select((termo, i) => termo?.Regras is not { } regras
                ? (null, [])
                : ResolverTermo(termo, regras, $"termos[{i}]", contexto, versoes)),
        ];
        return (
            [.. resolvidos.Select(static r => r.Termo).OfType<TermoExigidoFormulario>()],
            [.. lidos.Erros, .. resolvidos.SelectMany(static r => r.Erros), .. ConferirUnicidade(lidos.Entradas)]);
    }

    private static List<FieldError> ConferirUnicidade(IReadOnlyList<TermoExigidoInput?> entradas) =>
        FormaDoTermo.ConferirUnicidade([.. entradas.Select(static t => t is null ? null : ((string?, int?)?)(t.Codigo, t.Ordem))]);

    /// <summary>
    /// As condições do termo não dependem da versão: conferidas antes dela, as recusas do termo saem juntas. O termo só
    /// é criado com a versão que o catálogo tem.
    /// </summary>
    private static (TermoExigidoFormulario? Termo, List<FieldError> Erros) ResolverTermo(
        TermoLido termoLido,
        ExibicaoEObrigatoriedadeLidas regras,
        string campo,
        ContextoDoCatalogo contexto,
        IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes)
    {
        TermoExigidoInput entrada = termoLido.Entrada;
        List<FieldError> erros = [.. ConferirCondicoes(regras, $"{campo}.{TermoExigidoInput.CaminhoDasRegras}", contexto)];
        if (VersaoEscolhida(entrada.Termo, versoes) is not { } versao)
        {
            erros.Add(new($"{campo}.{TermoExigidoInput.CaminhoDoTermo}.versaoId", VersaoNaoEncontrada));
            return (null, erros);
        }

        if (!termoLido.FormaAceita || regras.Completas is not { } completas) return (null, erros);
        Result<TermoExigidoFormulario> termo = TermoExigidoFormulario.Criar(entrada.Codigo, entrada.Ordem, versao, completas.Exibicao, completas.Obrigatoriedade);
        erros.AddRange(termo.Errors.Select(erro => erro.NoCaminhoDe(campo)));
        return (termo.IsSuccess ? termo.Value : null, erros);
    }

    private static readonly DomainError VersaoNaoEncontrada = new(
        TermoExigidoFormularioErrorCodes.VersaoNaoEncontrada, "A versão informada não existe no catálogo de termos, ou pertence a outro termo.");

    private static VersaoTermoEscolhida? VersaoEscolhida(VersaoDoTermoInput? termo, IReadOnlyDictionary<Guid, VersaoTermoConsentimentoView> versoes) =>
        termo is { VersaoId: { } versaoId, TermoId: { } termoId } && versoes.TryGetValue(versaoId, out VersaoTermoConsentimentoView? versao) && versao.TermoId == termoId
            ? VersaoDoTermoNoCatalogo.Escolhida(versao)
            : null;

    private static IEnumerable<FieldError> ConferirCondicoes(
        ExibicaoEObrigatoriedadeLidas regras, string campo, ContextoDoCatalogo contexto) =>
    [
        .. ConferenciaDoItemNoCatalogo.SemanticaDoPredicado($"{campo}.exibicao", regras.Exibicao, contexto),
        .. ConferenciaDoItemNoCatalogo.SemanticaDoPredicado($"{campo}.obrigatoriedade.predicado", regras.PredicadoDaObrigatoriedade, contexto),
    ];

    /// <summary>
    /// A forma do termo sem leitura externa: código, ordem, exibição e obrigatoriedade coerente — só
    /// <c>QUANDO</c> tem predicado, e ele o tem sempre. A leitura é nula quando o termo vem nulo.
    /// </summary>
    private static TermoLido? LerForma(TermoExigidoInput? entrada, string campo, List<FieldError> erros)
    {
        if (entrada is null)
        {
            erros.Add(new(campo, new DomainError(TermoExigidoFormularioErrorCodes.EntradaMalformada, "O termo veio nulo.")));
            return null;
        }

        List<FieldError> recusasDaForma = FormaDoTermo.ValidarFormaBasica(entrada.Codigo, entrada.Ordem);
        erros.AddRange(recusasDaForma.Select(erro => erro.NoCaminhoDe(campo)));
        ExibicaoEObrigatoriedadeLidas regras = LerRegras(entrada.Regras, $"{campo}.{TermoExigidoInput.CaminhoDasRegras}");
        erros.AddRange(regras.Erros);
        return new TermoLido(entrada, regras, recusasDaForma);
    }

    private static ExibicaoEObrigatoriedadeLidas LerRegras(ExibicaoEObrigatoriedadeInput? entrada, string campo)
    {
        PredicadoLido exibicao = EntradaDeRegras.LerPredicado(entrada?.Exibicao);
        List<FieldError> erros = [.. exibicao.Recusas.Select(erro => erro.NoCaminhoDoItem($"{campo}.exibicao"))];
        (PredicadoDnf? predicado, Obrigatoriedade? obrigatoriedade) = LerObrigatoriedade(entrada?.Obrigatoriedade, $"{campo}.obrigatoriedade", erros);
        return new(exibicao.ParaAConferencia, predicado, obrigatoriedade, erros);
    }

    private static (PredicadoDnf? Predicado, Obrigatoriedade? Obrigatoriedade) LerObrigatoriedade(
        ObrigatoriedadeInput? entrada, string campo, List<FieldError> erros)
    {
        PredicadoLido predicado = EntradaDeRegras.LerPredicado(entrada?.Predicado);
        erros.AddRange(predicado.Recusas.Select(erro => erro.NoCaminhoDoItem($"{campo}.predicado")));
        string? tipo = entrada?.Tipo;
        bool valida = EntradaDeRegras.ObrigatoriedadeTemFormaValida(tipo, EntradaDeRegras.PredicadoEnviado(entrada?.Predicado));
        if (!valida)
        {
            erros.Add(new(campo, ObrigatoriedadeInvalida));
        }

        Obrigatoriedade? obrigatoriedade = valida && predicado.Recusas.Count == 0
            ? EntradaDeRegras.Obrigatoriedade(tipo, predicado.Completo) : null;
        return (predicado.ParaAConferencia, obrigatoriedade);
    }
}
