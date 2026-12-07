namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDaMudancaDosFormularios
{
    internal static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada antes, MudancaDaConfiguracao mudanca,
        CatalogoDosDadosCitados catalogo, GravacaoNoFormulario gravacao)
    {
        ArgumentNullException.ThrowIfNull(antes);
        ArgumentNullException.ThrowIfNull(mudanca);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(gravacao);
        ConhecimentoDosDados anterior = ConhecimentoDosDados.Da(antes, catalogo);
        ConfiguracaoDeclarada depois = antes.Depois(mudanca, gravacao);
        ConhecimentoDosDados posterior = ConhecimentoDosDados.Da(depois, catalogo);
        return [.. posterior.Coletas.SelectMany(coleta =>
            Recusas(anterior, posterior, depois.Coleta.Formularios.First(formulario => formulario.Codigo == coleta.Formulario.Codigo), gravacao))];
    }

    private static IEnumerable<FieldError> Recusas(ConhecimentoDosDados antes, ConhecimentoDosDados depois,
        FormularioProcesso formulario, GravacaoNoFormulario gravacao)
    {
        ColetaDoFormulario coleta = depois.Coletas.First(c => c.Formulario.Codigo == formulario.Codigo);
        bool alvo = formulario.Id == gravacao.Dono.Id;
        IReadOnlyList<FieldError> atuais = ConferenciaDasRegrasDosFormularios.DoFormulario(depois, formulario, gravacao.Momento);
        (HashSet<(string Regra, string Dado)> CitacoesValidas, bool TinhaCiclo) anterior = SituacaoAnterior(antes, formulario, gravacao.Momento);
        // Resultado pode recriar a recusa sem Origem, necessária para este filtro.
        IEnumerable<FieldError> foraDaConfiguracao = alvo
            ? ConferenciaDasRegrasDosFormularios.DasRegrasForaDaConfiguracao(depois, coleta, gravacao.Momento,
                [.. gravacao.TermosNaoDeclarados.Select(RegrasDoFormularioDaConfiguracao.DoTermoNaoDeclarado)])
            : [];
        return [.. atuais.Where(erro => !NaoSeJulga(erro, gravacao, depois.Catalogo.DependenciasDosDerivados))
            .Select(erro => Resultado(erro, coleta, anterior, alvo, gravacao)).OfType<FieldError>(),
            .. foraDaConfiguracao.Where(erro => !NaoSeJulga(erro, gravacao, depois.Catalogo.DependenciasDosDerivados))];
    }

    private static bool NaoSeJulga(FieldError erro, GravacaoNoFormulario gravacao,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependencias) =>
        erro.Error.Code == GrafoFormularioErrorCodes.CitaDadoNaoConhecido && erro.Origem is { } origem
        && DependeDeDadoNaoJulgado(origem, gravacao.DadosNaoJulgados, dependencias, []);

    private static bool DependeDeDadoNaoJulgado(string dado, IReadOnlySet<string> naoJulgados,
        IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependencias, HashSet<string> vistos) =>
        naoJulgados.Contains(dado)
        || (vistos.Add(dado) && (dependencias.GetValueOrDefault(dado) ?? [])
            .Concat(DerivadosDoSistema.DependenciasDoMembro(dado))
            .Any(origem => DependeDeDadoNaoJulgado(origem, naoJulgados, dependencias, vistos)));

    private static (HashSet<(string Regra, string Dado)> CitacoesValidas, bool TinhaCiclo) SituacaoAnterior(
        ConhecimentoDosDados conhecimento, FormularioProcesso formulario, MomentoDaConferencia momento)
    {
        ColetaDoFormulario? coleta = conhecimento.Coletas.FirstOrDefault(c => c.Formulario.Codigo == formulario.Codigo);
        if (coleta is null) return ([], false);
        IReadOnlyList<FieldError> erros = ConferenciaDasRegrasDosFormularios.DoFormulario(conhecimento, formulario, momento);
        HashSet<(string Regra, string Dado)> recusadas = [.. erros.Select(erro => Chave(erro, coleta)).OfType<(string Regra, string Dado)>()];
        HashSet<(string Regra, string Dado)> validas = [.. coleta.Regras.SelectMany(regra => regra.Citacoes.Select(citacao => (regra.Identidade, citacao.Dado)))
            .Where(citacao => !recusadas.Contains(citacao))];
        return (validas, erros.Any(static erro => erro.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo));
    }

    private static FieldError? Resultado(FieldError atual, ColetaDoFormulario coleta,
        (HashSet<(string Regra, string Dado)> CitacoesValidas, bool TinhaCiclo) anterior, bool alvo, GravacaoNoFormulario gravacao)
    {
        RegraDoFormulario? regra = RegraDaRecusa(atual, coleta);
        if (alvo && ParteEnviada(regra, gravacao.Momento)) return RecusaEnviada(atual, coleta, regra, gravacao.Posicoes);
        if (atual.Error.Code == GrafoFormularioErrorCodes.GrafoComCiclo)
            return anterior.TinhaCiclo ? null : Identificada(atual, coleta, null);
        if (Chave(atual, coleta) is not { } chave || !anterior.CitacoesValidas.Contains(chave)) return null;
        string texto = CitacoesDosFormularios.TextoDaCitacaoOrfa(chave.Dado, chave.Regra, coleta.Formulario.Codigo.Valor);
        return new FieldError(null, new DomainError(atual.Error.Code, texto));
    }

    private static FieldError RecusaEnviada(FieldError atual, ColetaDoFormulario coleta, RegraDoFormulario? regra, PosicoesEnviadas posicoes)
    {
        string? campo = regra is null || atual.Field is null ? null : posicoes.CampoDaCitacao(coleta, regra, atual.Field[(regra.Caminho.Length + 1)..]);
        return campo is null ? Identificada(atual, coleta, regra) : atual with { Field = campo };
    }

    private static FieldError Identificada(FieldError atual, ColetaDoFormulario coleta, RegraDoFormulario? regra) =>
        new(null, ConferenciaDasRegrasDosFormularios.ComIdentificacao(atual.Error, coleta.Formulario.Codigo.Valor, regra?.Identidade), atual.Origem);

    private static (string Regra, string Dado)? Chave(FieldError erro, ColetaDoFormulario coleta) =>
        RegraDaRecusa(erro, coleta) is { Identidade.Length: > 0 } regra && erro.Origem is { } dado
            ? (regra.Identidade, dado) : null;

    private static RegraDoFormulario? RegraDaRecusa(FieldError erro, ColetaDoFormulario coleta) =>
        erro.Field is null ? null : coleta.Regras.OrderByDescending(static regra => regra.Caminho.Length)
            .FirstOrDefault(regra => erro.Field.StartsWith(regra.Caminho + ".", StringComparison.Ordinal));

    private static bool ParteEnviada(RegraDoFormulario? regra, MomentoDaConferencia momento) => regra is null
        ? momento.JulgaItens
        : regra.Caminho.StartsWith("paginas[", StringComparison.Ordinal) ? momento.JulgaPaginas
        : regra.Caminho.StartsWith("termos[", StringComparison.Ordinal) ? momento.JulgaTermos
        : regra.Caminho.StartsWith("grupos[", StringComparison.Ordinal) ? momento.JulgaGrupos
        : momento.JulgaItens;

}
