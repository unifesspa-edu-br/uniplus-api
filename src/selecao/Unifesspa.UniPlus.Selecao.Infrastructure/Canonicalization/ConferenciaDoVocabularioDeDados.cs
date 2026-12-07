namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere os códigos, ordens e referências dos dados congelados.</summary>
internal static class ConferenciaDoVocabularioDeDados
{
    private static DomainError Malformado(string mensagem) => new(ErrosCodecEnvelope.EnvelopeMalformado, mensagem);

    // Produtor único no processo, contando os campos dos grupos; ordem única dentro de cada
    // formulário, entre itens e grupos, e dentro de cada grupo; código de grupo único no processo e
    // fora do espaço de códigos dos dados.
    internal static DomainError? ConferirCodigosEOrdens(
        BlocoDeDadosEDerivacao bloco,
        HashSet<string> coletados,
        HashSet<string> codigosDeGrupo)
    {
        HashSet<(Guid?, int)> ordens = [];
        DomainError? erro = ConferirDadosColetados(bloco.Dados, coletados, ordens);
        if (erro is not null)
        {
            return erro;
        }

        return ConferirGrupos(bloco.Grupos, coletados, codigosDeGrupo, ordens);
    }

    private static DomainError? ConferirGrupos(
        IReadOnlyList<GrupoColetado> grupos, HashSet<string> coletados, HashSet<string> codigosDeGrupo,
        HashSet<(Guid?, int)> ordens)
    {
        foreach (GrupoColetado grupo in grupos)
        {
            if (ConferirGrupo(grupo, coletados, codigosDeGrupo, ordens) is { } incoerencia)
            {
                return incoerencia;
            }
        }

        // Depois de todos os campos: o código de grupo não coincide com dado coletado, item ou campo.
        return codigosDeGrupo.Overlaps(coletados)
            ? Malformado("'gruposDosFormularios': um código de grupo coincide com o de um dado coletado.")
            : null;
    }

    private static DomainError? ConferirDadosColetados(
        IReadOnlyList<DadoColetado> dados, HashSet<string> coletados, HashSet<(Guid?, int)> ordens)
    {
        foreach (DadoColetado dado in dados)
        {
            if (!coletados.Add(dado.DadoCodigo))
            {
                return Malformado("'dadosDosFormularios': um dado aparece mais de uma vez.");
            }

            if (!ordens.Add((dado.FormularioId, dado.Ordem)))
            {
                return Malformado("'dadosDosFormularios': a mesma ordem é usada por mais de um dado do formulário.");
            }
        }

        return null;
    }

    private static DomainError? ConferirGrupo(
        GrupoColetado grupo,
        HashSet<string> coletados,
        HashSet<string> codigosDeGrupo,
        HashSet<(Guid?, int)> ordens)
    {
        if (!codigosDeGrupo.Add(grupo.Codigo))
        {
            return Malformado("'gruposDosFormularios': o mesmo código aparece em mais de um grupo.");
        }

        if (!ordens.Add((grupo.FormularioId, grupo.Ordem)))
        {
            return Malformado("'gruposDosFormularios': a mesma ordem é usada por mais de um item ou grupo do formulário.");
        }

        return ConferirCamposDoGrupo(grupo, coletados);
    }

    private static DomainError? ConferirCamposDoGrupo(GrupoColetado grupo, HashSet<string> coletados)
    {
        HashSet<int> ordensNoGrupo = [];
        foreach (DadoColetado campo in grupo.Subitens)
        {
            if (ConferirCampo(grupo, campo, coletados, ordensNoGrupo) is { } erro)
            {
                return erro;
            }
        }

        return null;
    }

    private static DomainError? ConferirCampo(GrupoColetado grupo, DadoColetado campo, HashSet<string> coletados, HashSet<int> ordens)
    {
        if (!coletados.Add(campo.DadoCodigo))
        {
            return Malformado("'gruposDosFormularios': um dado aparece mais de uma vez.");
        }

        return !ordens.Add(campo.Ordem)
            ? Malformado("'gruposDosFormularios': a mesma ordem é usada por mais de um campo do grupo.")
            : null;
    }

    internal static DomainError? ConferirDerivados(
        IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao,
        HashSet<string> coletados,
        HashSet<string> codigosDeGrupo,
        HashSet<string> universo)
    {
        HashSet<string> derivados = new(StringComparer.Ordinal);
        foreach (ConfiguracaoDerivacaoDado config in regrasDerivacao)
        {
            DomainError? erro = ConferirCodigoDerivado(config, derivados, coletados, codigosDeGrupo);
            if (erro is not null)
            {
                return erro;
            }

            universo.Add(config.CodigoDado);
        }

        return null;
    }

    private static DomainError? ConferirCodigoDerivado(
        ConfiguracaoDerivacaoDado config, HashSet<string> derivados, HashSet<string> coletados, HashSet<string> codigosDeGrupo)
    {
        if (!derivados.Add(config.CodigoDado))
        {
            return Malformado("'calculosDosDados': um dado tem mais de uma configuração de derivação.");
        }

        return ConferirDadoDaOferta(config.CodigoDado) ?? ConferirColisaoDoDerivado(config, coletados, codigosDeGrupo);
    }

    private static DomainError? ConferirDadoDaOferta(string codigo) =>
        CalculadosPelaOfertaDeVagas.Dados.Contains(codigo)
            ? Malformado("'calculosDosDados': um dado derivado da oferta de vagas não pode ser gravado.") : null;

    private static DomainError? ConferirColisaoDoDerivado(ConfiguracaoDerivacaoDado config, HashSet<string> coletados, HashSet<string> codigosDeGrupo) =>
        coletados.Contains(config.CodigoDado) || codigosDeGrupo.Contains(config.CodigoDado)
            ? Malformado($"'calculosDosDados': {RegrasDaColeta.MensagemDeColisao}")
            : null;

    // Toda citação de regra de derivação gravada existe em coletados e derivados, inclusive os que a
    // oferta define. A completude das citações de gatilho é recusa da fatia de dependência declarada, não
    // desta: o grafo conjunto ignora de propósito a citação a dado ausente.
    internal static DomainError? ConferirCitacoes(
        IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao,
        IReadOnlyList<ConfiguracaoDerivacaoDado> efetivas,
        HashSet<string> universo)
    {
        universo.UnionWith(efetivas.Select(static d => d.CodigoDado));
        foreach (ConfiguracaoDerivacaoDado config in regrasDerivacao)
        {
            CondicaoRegraDerivacao? ausente = config.Regras
                .SelectMany(static regra => regra.Condicoes)
                .FirstOrDefault(condicao => !universo.Contains(condicao.Dado));
            if (ausente is not null)
            {
                return Malformado(
                    "'calculosDosDados': a derivação cita um dado que o processo não coleta nem deriva.");
            }
        }

        return null;
    }

}
