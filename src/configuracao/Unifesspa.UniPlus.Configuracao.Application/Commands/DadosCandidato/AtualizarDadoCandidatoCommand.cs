namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Edita o nome, a descrição e o componente de exibição, que valem também no dado de sistema; os eixos têm a alteração
/// própria, <see cref="AlterarDefinicaoDoDadoCandidatoCommand"/>.
/// </summary>
public sealed record AtualizarDadoCandidatoCommand(Guid Id, string Nome, string? Descricao, string? ComponenteExibicao) : ICommand<Result>;
