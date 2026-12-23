namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que o comprovante de um formulário de convocação guarda: as respostas dele e o que ele cita de fora, copiado no envio
/// para o comprovante não depender do que mude depois. São o nome da pessoa, que ela informou na inscrição, e as pessoas dos
/// grupos de outros formulários por que os documentos se repetem.
/// </summary>
internal static class ConteudoDoComprovanteDaConvocacao
{
    /// <param name="enviado">O formulário da convocação, como o envio o deixou.</param>
    /// <param name="daInscricao">O que a pessoa respondeu na inscrição, com as definições dela, que dizem o que se cifra.</param>
    /// <param name="avaliacao">A avaliação do envio, de onde vêm os documentos e a ordem das pessoas.</param>
    public static PreenchimentoDoCandidato Compor(
        FormularioDaInscricao enviado, FormularioDaInscricao daInscricao, ResultadoDaAvaliacaoDaInscricao avaliacao)
    {
        PreenchimentoDoCandidato proprio = enviado.PreenchimentoParaOComprovante();
        PreenchimentoDoCandidato nome = daInscricao.PreenchimentoParaOComprovante();
        HashSet<string> copiados = [.. DadosDoNome(daInscricao.Preenchimento.Respostas)
            .Where(codigo => !proprio.Respostas.ContainsKey(codigo) && !proprio.RespostasSensiveis.ContainsKey(codigo))];
        return PreenchimentoDoCandidato
            .Criar(proprio.Opcoes, ComOsDadosDoNome(proprio.Respostas, nome.Respostas, copiados),
                ComOsGruposCitados(proprio.Grupos, avaliacao), proprio.Aceites)
            .ComRespostasSensiveis(ComOsDadosDoNome(proprio.RespostasSensiveis, nome.RespostasSensiveis, copiados));
    }

    // O nome social de quem não optou por ele não vai ao comprovante.
    private static IEnumerable<string> DadosDoNome(IReadOnlyDictionary<string, JsonElement> respostas) =>
        PreferenciaDoNome.DadosDoNome.Where(codigo =>
            codigo != ConjuntoBasicoDaInscricao.NomeSocial || PreferenciaDoNome.DesejaNomeSocial(respostas));

    private static Dictionary<string, JsonElement> ComOsDadosDoNome(
        IReadOnlyDictionary<string, JsonElement> proprias, IReadOnlyDictionary<string, JsonElement> daInscricao, HashSet<string> copiados) =>
        proprias.Concat(daInscricao.Where(r => copiados.Contains(r.Key)))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> ComOsGruposCitados(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> proprios, ResultadoDaAvaliacaoDaInscricao avaliacao)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new(proprios, StringComparer.Ordinal);
        HashSet<string> citados = [.. avaliacao.Documentos.DosFormulariosAvaliados
            .Where(static d => d.OcorrenciaId is not null && d.Situacao != SituacaoDoDocumento.NaoExigido)
            .Select(static d => d.GrupoCodigo).OfType<string>()];
        foreach (AvaliacaoGrupo grupo in avaliacao.Formulario.Grupos.Where(g => citados.Contains(g.Codigo)))
        {
            grupos.TryAdd(grupo.Codigo, [.. grupo.Ocorrencias.Select(SoAIdentidade)]);
        }

        return grupos;
    }

    // Só o que dá título à pessoa. O parentesco vai apenas na ocorrência da própria pessoa candidata, que é por onde se sabe
    // que ela é «Você»; o das demais é dado delas e o comprovante não precisa dele.
    private static OcorrenciaDeGrupoInscricao SoAIdentidade(AvaliacaoOcorrencia ocorrencia)
    {
        Dictionary<string, JsonElement> parentesco = ocorrencia.Dados
            .Where(static d => d.Key == CandidatoComoMembro.DadoParentesco && d.Value is { Estado: EstadoDado.Resolvido, Valor: not null })
            .ToDictionary(static d => d.Key, static d => d.Value.Valor!.Value, StringComparer.Ordinal);
        return new(ocorrencia.Id, CandidatoComoMembro.EhDoCandidato(parentesco)
            ? parentesco : new Dictionary<string, JsonElement>(StringComparer.Ordinal));
    }
}
