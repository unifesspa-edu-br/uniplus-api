namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Mappings;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As regras do formulário do recurso, como a versão do edital que rege o prazo as publicou.</summary>
internal sealed class RegrasDoFormularioDoRecurso
{
    private readonly ConfiguracaoAvaliavel _configuracao;

    private RegrasDoFormularioDoRecurso(ConfiguracaoAvaliavel configuracao, RespostasAdmitidas admitidas)
    {
        _configuracao = configuracao;
        Admitidas = admitidas;
    }

    internal RespostasAdmitidas Admitidas { get; }

    internal static Result<RegrasDoFormularioDoRecurso> De(ResultadoRecorrivel resultado)
    {
        ConfiguracaoPublicada publicada = resultado.Envelope.Configuracao;
        Result<DefinicaoAvaliavel> avaliavel = DefinicaoAvaliavelDoProcesso.DoCongelado(resultado.Envelope, []);

        return avaliavel.IsFailure
            ? Result<RegrasDoFormularioDoRecurso>.Failure(avaliavel.Error!)
            : Result<RegrasDoFormularioDoRecurso>.Success(new(
                ConfiguracaoAvaliavelDoProcesso.DoCongelado(publicada, avaliavel.Value!, []) with { FormulariosAvaliados = [resultado.Formulario] },
                ContextoDaVersaoFixadaResolver.ComAsOpcoes(
                    ContextoDaVersaoFixadaResolver.Admitidas(publicada, [resultado.Formulario]), avaliavel.Value!.Ofertas)));
    }

    /// <summary>Diz, com estas respostas, quais perguntas aparecem e quais são obrigatórias.</summary>
    internal AvaliacaoFormulario Avaliar(
        IReadOnlyDictionary<string, JsonElement> respostas,
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos,
        EnvioDasRespostas envio)
    {
        EntradaDaAvaliacaoDaInscricao entrada = new(
            respostas, InscricaoRequestMapper.ParaAvaliacao(grupos), new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
            AvaliacaoDaInscricao.CodigosDasPaginasAvaliadas(_configuracao), envio, EntradaDaAvaliacaoDaInscricao.SemApresentacoes);

        return AvaliacaoDaInscricao.DosFormulariosAvaliados(_configuracao, AvaliacaoDaInscricao.AvaliarFormulario(
            _configuracao, EntradaDaAvaliacaoDaInscricao.Montar(Admitidas.Definicoes, entrada)));
    }
}
