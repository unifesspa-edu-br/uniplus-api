namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz que decisões de um tipo a pessoa teve num resultado publicado. Cada tipo de decisão tem a sua implementação, na parte do
/// sistema que toma a decisão; enquanto ela não existe, o sistema não recebe recurso contra aquele tipo.
/// </summary>
public interface IDecisoesDaPessoaNoResultado
{
    TipoMotivoDeDecisao TipoDeDecisao { get; }

    /// <summary>Se, com esta configuração, o sistema consegue dizer que decisões cada pessoa teve no resultado.</summary>
    bool Conhece(ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso);

    /// <summary>
    /// As decisões da pessoa no resultado. Quem não consegue afirmar responde que não conhece, nunca que a pessoa não participou.
    /// </summary>
    Task<ParticipacaoNoResultado> ObterAsync(ResultadoRecorrivel resultado, Inscricao inscricao, CancellationToken cancellationToken);
}
