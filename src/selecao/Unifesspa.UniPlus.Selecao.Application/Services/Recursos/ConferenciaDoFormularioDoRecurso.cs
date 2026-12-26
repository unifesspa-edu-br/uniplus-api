namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O preenchimento do recurso na forma em que se grava, com as recusas do formulário, dos termos e da justificativa.</summary>
public sealed record FormularioDoRecursoConferido(ConteudoDoRecurso Conteudo, IReadOnlyList<FieldError> Recusas);

/// <summary>Confere o preenchimento do recurso pelo formulário da versão do edital que rege o prazo, com as mesmas regras da inscrição.</summary>
internal static class ConferenciaDoFormularioDoRecurso
{
    // Com identificador repetido no grupo não se sabe a que pessoa cada resposta pertence, e a avaliação não tem como seguir.
    public static Result<FormularioDoRecursoConferido> Conferir(
        ResultadoRecorrivel resultado, PreenchimentoDoCandidato recebido, EnvioDasRespostas envio)
    {
        Result<RegrasDoFormularioDoRecurso> regras = RegrasDoFormularioDoRecurso.De(resultado);
        if (regras.IsFailure)
        {
            return Result<FormularioDoRecursoConferido>.Failure(regras.Error!);
        }

        FieldError[] deForma = [.. RecusasDeForma(regras.Value!.Admitidas, recebido)];
        return deForma.Any(static recusa => recusa.Error.Code == InscricaoErrorCodes.GrupoIdDuplicado)
            ? Result<FormularioDoRecursoConferido>.ValidationFailure(deForma)
            : Result<FormularioDoRecursoConferido>.Success(Avaliar(regras.Value, recebido, envio, deForma));
    }

    private static IEnumerable<FieldError> RecusasDeForma(RespostasAdmitidas admitidas, PreenchimentoDoCandidato recebido) =>
        PreenchimentoDoCandidato.RecusasDeForma(recebido.Respostas, recebido.Grupos, admitidas, envio: true)
            .Concat(recebido.RecusasDosAceites(admitidas.Termos));

    private static FormularioDoRecursoConferido Avaliar(
        RegrasDoFormularioDoRecurso regras, PreenchimentoDoCandidato recebido, EnvioDasRespostas envio, FieldError[] deForma)
    {
        RespostasAdmitidas admitidas = regras.Admitidas;
        AvaliacaoFormulario avaliacao = regras.Avaliar(recebido.Respostas, recebido.Grupos, envio);
        List<FieldError> recusas = PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(deForma, avaliacao);
        recusas.AddRange(VeredictoDeSubmissao.Avaliar(avaliacao, admitidas.Termos, recebido.Aceites, envio.Dia)
            .Where(recusa => ConferenciaDasRespostasDoEnvio.ManterRecusa(recusa, recusas)));
        PreenchimentoDoCandidato aceito = recebido.SemValoresNulos().NaFormaCanonica(admitidas.Definicoes).QueSeAplicam(avaliacao.Dados, avaliacao.Grupos);
        recusas.AddRange(RecusaDaJustificativa(aceito.Respostas, admitidas, recusas));

        return new(ConteudoDoRecurso.Criar(aceito.Respostas, aceito.Grupos, aceito.Aceites), recusas);
    }

    /// <summary>
    /// Todo recurso é justificado (UNI-REQ-0271). A justificativa é o texto livre do formulário: sem nenhum preenchido, o recurso é
    /// recusado, mesmo que o edital não tenha marcado o campo como obrigatório. O formulário sem campo de texto não tem onde
    /// justificar, e a falta dele não impede a pessoa de recorrer.
    /// </summary>
    private static IEnumerable<FieldError> RecusaDaJustificativa(
        IReadOnlyDictionary<string, JsonElement> respostas, RespostasAdmitidas admitidas, List<FieldError> recusas)
    {
        string[] textos =
        [
            .. admitidas.Definicoes
                .Where(definicao => definicao.Value is { Tipo: TipoDoValorDeResposta.Texto, Identificador: false } && admitidas.DoNivelSuperior.Contains(definicao.Key))
                .Select(static definicao => definicao.Key),
        ];
        bool semLugarOuJaResolvida = textos.Length == 0
            || textos.Any(codigo => respostas.TryGetValue(codigo, out JsonElement valor) && !RespostaDeCampo.EstaVazia(valor))
            || recusas.Any(recusa => textos.Contains(recusa.Field));

        return semLugarOuJaResolvida
            ? []
            : [new FieldError(textos.Length == 1 ? textos[0] : null, new DomainError(RecursoErrorCodes.SemJustificativa, "Escreva por que você discorda da decisão."))];
    }
}
