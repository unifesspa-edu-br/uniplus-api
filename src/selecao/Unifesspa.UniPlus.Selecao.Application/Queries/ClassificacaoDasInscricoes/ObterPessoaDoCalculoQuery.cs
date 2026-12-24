namespace Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Uma pessoa de um curso num cálculo da classificação registrado, com as edições do ENEM comparadas.</summary>
/// <param name="Item">O item em que o acesso foi decidido: a consulta lê a mesma versão publicada.</param>
public sealed record ObterPessoaDoCalculoQuery(
    Guid ProcessoSeletivoId, ItemDaClassificacao Item, CursoDeUmCalculo Curso, Guid InscricaoId) : IQuery<Result<DetalheDaPessoaDoCalculoDto>>;
