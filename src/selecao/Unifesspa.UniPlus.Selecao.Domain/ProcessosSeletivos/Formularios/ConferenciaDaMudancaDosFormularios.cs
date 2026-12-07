namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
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
        PosicoesEnviadas posicoes = PosicoesDaColeta(coleta);
        IReadOnlyList<FieldError> atuais = ConferenciaDasRegrasDosFormularios.DoFormulario(depois, formulario, gravacao.Momento, posicoes);
        IReadOnlyList<FieldError> enviados = ConferenciaDasRegrasDosFormularios.DoFormulario(depois, formulario, gravacao.Momento, gravacao.Posicoes);
        HashSet<(string Regra, string Dado)> anteriores = CitacoesValidasAntes(antes, formulario, gravacao.Momento);
        return [.. atuais.Select((erro, i) => Resultado(erro, enviados[i], coleta, anteriores, alvo, gravacao.Momento)).OfType<FieldError>()];
    }

    private static HashSet<(string Regra, string Dado)> CitacoesValidasAntes(
        ConhecimentoDosDados conhecimento, FormularioProcesso formulario, MomentoDaConferencia momento)
    {
        ColetaDoFormulario? coleta = conhecimento.Coletas.FirstOrDefault(c => c.Formulario.Codigo == formulario.Codigo);
        if (coleta is null) return [];
        HashSet<(string Regra, string Dado)> recusadas = [.. ConferenciaDasRegrasDosFormularios
            .DoFormulario(conhecimento, formulario, momento, PosicoesDaColeta(coleta))
            .Select(erro => Chave(erro, coleta)).OfType<(string Regra, string Dado, string Codigo)>()
            .Select(static chave => (chave.Regra, chave.Dado))];
        return [.. coleta.Regras.SelectMany(regra => regra.Citacoes.Select(citacao => (regra.Identidade, citacao.Dado)))
            .Where(citacao => !recusadas.Contains(citacao))];
    }

    private static FieldError? Resultado(FieldError atual, FieldError enviado, ColetaDoFormulario coleta,
        HashSet<(string Regra, string Dado)> anteriores, bool alvo, MomentoDaConferencia momento)
    {
        RegraDoFormulario? regra = RegraDaRecusa(atual, coleta);
        if (alvo && ParteEnviada(regra, momento))
        {
            if (momento != MomentoDaConferencia.AplicacaoDeModelo) return enviado with { Error = atual.Error };
            if (regra is not null)
                return new FieldError(null, ConferenciaDasRegrasDosFormularios.ComIdentificacao(
                    atual.Error, coleta.Formulario.Codigo.Valor, regra.Identidade), atual.Origem);
            return new FieldError(null, new DomainError(atual.Error.Code,
                $"{atual.Error.Message} Formulário: {coleta.Formulario.Codigo.Valor}."));
        }
        if (Chave(atual, coleta) is not { } chave || !anteriores.Contains((chave.Regra, chave.Dado))) return null;
        DomainError orfa = CitacoesDosFormularios.ErroDaCitacaoOrfa(chave.Dado, chave.Regra, coleta.Formulario.Codigo.Valor);
        return new FieldError(null, new DomainError(atual.Error.Code, orfa.Message));
    }

    private static (string Regra, string Dado, string Codigo)? Chave(FieldError erro, ColetaDoFormulario coleta) =>
        RegraDaRecusa(erro, coleta) is { Identidade.Length: > 0 } regra && erro.Origem is { } dado
            ? (regra.Identidade, dado, erro.Error.Code) : null;

    private static RegraDoFormulario? RegraDaRecusa(FieldError erro, ColetaDoFormulario coleta) =>
        erro.Field is null ? null : coleta.Regras.OrderByDescending(static regra => regra.Caminho.Length)
            .FirstOrDefault(regra => erro.Field.StartsWith(regra.Caminho + ".", StringComparison.Ordinal));

    private static bool ParteEnviada(RegraDoFormulario? regra, MomentoDaConferencia momento) => regra is null
        ? momento.JulgaItensEGrupos
        : regra.Caminho.StartsWith("paginas[", StringComparison.Ordinal) ? momento.JulgaPaginas
        : regra.Caminho.StartsWith("termos[", StringComparison.Ordinal) ? momento.JulgaTermos
        : momento.JulgaItensEGrupos;

    private static PosicoesEnviadas PosicoesDaColeta(ColetaDoFormulario coleta) => new(
        [.. coleta.Itens.Select(static item => item.DadoCodigo)], [.. coleta.Grupos.Select(static grupo => grupo.Codigo)],
        coleta.Grupos.ToDictionary(static grupo => grupo.Codigo, static grupo => (IReadOnlyList<string>)[.. grupo.Subitens.Select(static item => item.DadoCodigo)], StringComparer.Ordinal),
        [.. coleta.Secoes.Select(static pagina => pagina.Codigo)], [.. coleta.Termos.Select(static termo => termo.Codigo)]);
}
