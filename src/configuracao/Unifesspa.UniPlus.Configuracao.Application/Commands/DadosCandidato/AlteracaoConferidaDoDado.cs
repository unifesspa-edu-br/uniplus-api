namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A alteração de um dado que o agregado aceita é conferida contra o que cita o dado (ADR-0136) antes de
/// gravar: as regras padrão de outros derivados, os agregados, os modelos de formulário e as regras de
/// aplicabilidade das modalidades. A recusa descarta o dado rastreado, que a validação do agregado e a das
/// citações usam com a alteração já aplicada.
/// </summary>
public sealed class AlteracaoConferidaDoDado(
    IDadoCandidatoRepository repository,
    IPrecedenciaFaseRepository precedenciaRepository,
    IModeloFormularioRepository modeloRepository,
    IModalidadeRepository modalidadeRepository,
    IUnitOfWork unitOfWork)
{
    public async Task<Result> AplicarAsync(
        Guid id,
        IReadOnlyList<FieldError> recusasDoPedido,
        Func<DadoCandidato, CatalogoDeDados, Result> alteracao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(alteracao);

        // A alteração é conferida contra as regras padrão do catálogo inteiro: as escritas dessas regras e
        // esta são serializadas.
        await repository.TravarRegrasPadraoParaEscritaAsync(cancellationToken).ConfigureAwait(false);

        // Os modelos e as modalidades,
        // que são a carga pesada, só são lidos depois de o próprio dado aceitar a alteração.
        return await MutacaoDoDado.AplicarAsync(
            id, recusasDoPedido, dado => AlterarAsync(dado, alteracao, cancellationToken), repository, unitOfWork, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Result> AlterarAsync(
        DadoCandidato dado, Func<DadoCandidato, CatalogoDeDados, Result> alteracao, CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidato> dados = await repository.ListarTodosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PrecedenciaFase> precedencias = await precedenciaRepository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);
        CatalogoDeDados antes = new(dados, precedencias);

        Result alterar = alteracao(dado, antes);

        return alterar.IsFailure ? alterar : await ConferirCitacoesAsync(dado, antes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirCitacoesAsync(DadoCandidato dado, CatalogoDeDados antes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ModeloFormulario> modelos = await modeloRepository.ListarTodosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Modalidade> modalidades = await modalidadeRepository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);

        CatalogoDeDados depois = new([.. antes.Dados.Where(outro => outro.Id != dado.Id), dado], antes.Precedencias);
        List<FieldError> citacoes = ConferenciaDasCitacoesDoDado.Conferir(dado.Codigo, antes, depois, modelos, modalidades);
        if (citacoes.Count == 0)
        {
            return Result.Success();
        }

        // O agregado já recebeu a alteração; sem descartar, o save do Wolverine a gravaria.
        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Result.ValidationFailure(citacoes);
    }
}
