namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Monta uma linha por pessoa e pergunta, com os documentos que a resposta dispensou: primeiro as respostas de sim ou não; em cada parte, a
/// pessoa candidata e os familiares na ordem informada, e de cada pessoa na ordem do formulário. A ordem não olha o que foi respondido, que
/// quem consulta pode não ver.
/// </summary>
internal static class RespostasQueDispensaramDoCadastro
{
    private static readonly string SimOuNao = CodigoComRotulo<FormaDoValorDoItem>.De(FormaDoValorDoItem.SimOuNao).Codigo;

    internal static IReadOnlyList<RespostaQueDispensouDto>? Montar(
        ConfiguracaoVigente vigente, DadosDaVersao versao, DocumentosEDadosDoCadastro lido)
    {
        if (lido.Dispensas is not { } dispensas) return null;

        IEnumerable<(RespostaQueDispensouDto Resposta, DispensaLida Primeira, DadoDoProcesso Pergunta)> linhas = dispensas
            .GroupBy(static dispensa => (dispensa.DeQuem?.GrupoCodigo, dispensa.DeQuem?.OcorrenciaId, dispensa.Dado))
            .Select(respostas => Linha([.. respostas], versao, lido.DadosLidos));
        return EmOrdem(linhas, FormularioDeCadaPergunta(vigente.Configuracao.Coleta));
    }

    private static RespostaQueDispensouDto[] EmOrdem(
        IEnumerable<(RespostaQueDispensouDto Resposta, DispensaLida Primeira, DadoDoProcesso Pergunta)> linhas,
        Dictionary<string, int> formularios) =>
    [
        .. linhas
            .OrderBy(static linha => string.Equals(linha.Resposta.Resposta.Tipo.Codigo, SimOuNao, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(static linha => Math.Min(linha.Primeira.Posicao, 0))
            .ThenBy(static linha => linha.Primeira.DeQuem?.GrupoCodigo, StringComparer.Ordinal)
            .ThenBy(static linha => linha.Primeira.Posicao)
            .ThenBy(linha => linha.Primeira.DeQuem is null ? formularios.GetValueOrDefault(linha.Pergunta.Codigo) : 0)
            // A ordem da pergunta já segue a das seções dentro do formulário.
            .ThenBy(static linha => linha.Pergunta.Ordem ?? 0).ThenBy(static linha => linha.Pergunta.Codigo, StringComparer.Ordinal)
            .Select(static linha => linha.Resposta),
    ];

    private static (RespostaQueDispensouDto Resposta, DispensaLida Primeira, DadoDoProcesso Pergunta) Linha(
        IReadOnlyList<DispensaLida> respostas, DadosDaVersao versao, DadosAnalisadosLidos lidos)
    {
        DispensaLida primeira = respostas[0];
        DadoDoProcesso pergunta = RespostaNoEnvio.NaVersao(primeira.Dado, primeira.DeQuem is not null, primeira.DeQuem?.GrupoCodigo, versao)
            ?? throw new InvalidOperationException("A versão da chamada não tem a pergunta de uma resposta que ela avalia.");
        DadoAnalisadoDto resposta = lidos.ComoAparecem([ItensDaInscricao.RespondidoOuNao(pergunta, primeira.Resposta)])[0];
        return (new(resposta, [.. respostas.Select(dispensa => ComOGrupo(dispensa, versao))]) { Pessoa = primeira.DeQuem }, primeira, pergunta);
    }

    private static Dictionary<string, int> FormularioDeCadaPergunta(ColetaDeclarada coleta)
    {
        List<Guid?> formularios = [.. coleta.Formularios.Select(static formulario => (Guid?)formulario.Id)];
        return coleta.Itens.DistinctBy(static campo => campo.DadoCodigo)
            .ToDictionary(static campo => campo.DadoCodigo, campo => formularios.IndexOf(campo.FormularioId), StringComparer.Ordinal);
    }

    private static DocumentoDispensadoDto ComOGrupo(DispensaLida dispensa, DadosDaVersao versao) =>
        dispensa.GrupoInteiro is { } codigo
            ? dispensa.Documento with
            {
                GrupoRotulo = versao.Grupos.First(grupo => string.Equals(grupo.Codigo, codigo, StringComparison.Ordinal)).Rotulo,
            }
            : dispensa.Documento;

    private static Dictionary<(bool DoGrupo, string Dado), (int Formulario, int Pagina, int Ordem)> Perguntas(ConfiguracaoVigente vigente)
    {
        ColetaDeclarada coleta = vigente.Configuracao.Coleta;
        return coleta.Formularios.SelectMany((formulario, indice) => DoFormulario(coleta, formulario, indice))
            .Concat(coleta.GruposColetados.SelectMany(static grupo => grupo.Subitens)
                .Select(static campo => (Chave: (DoGrupo: true, campo.DadoCodigo), Posicao: (0, 0, campo.Ordem))))
            .DistinctBy(static pergunta => pergunta.Chave)
            .ToDictionary(static pergunta => pergunta.Chave, static pergunta => pergunta.Posicao);
    }

    private static IEnumerable<((bool DoGrupo, string Dado) Chave, (int, int, int) Posicao)> DoFormulario(
        ColetaDeclarada coleta, FormularioProcesso formulario, int indice)
    {
        List<string> paginas = [.. formulario.Paginas.Select(static pagina => pagina.Codigo)];
        return coleta.Itens.Where(campo => campo.FormularioId == formulario.Id)
            .Select(campo => ((DoGrupo: false, campo.DadoCodigo), (indice, paginas.IndexOf(campo.PaginaCodigo ?? string.Empty), campo.Ordem)));
    }
}
