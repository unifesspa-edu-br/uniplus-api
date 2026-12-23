namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Monta a lista de convocados a partir do resultado definitivo publicado, ou soma o que impede de montá-la. Não grava.
/// </summary>
public sealed class MontagemDaProposta(IFaseNaVersaoVigente fases, IClassificacaoDefinitivaPublicada classificacoes)
{
    public async Task<Result<PropostaDaChamada>> MontarAsync(
        PedidoDaProposta pedido, FaseNaVersaoVigente fase, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(fase);
        FieldError[] doNumero = [.. Chamada.RecusasDoNumero(pedido.Numero)];

        // Sem fase em chamadas não há lista a montar, e o resultado nem é lido.
        return fase.OrganizadaEmChamadas
            ? await MontarPeloResultadoAsync(pedido, fase, doNumero, instante, cancellationToken).ConfigureAwait(false)
            : Result<PropostaDaChamada>.ValidationFailure([new FieldError(null, ChamadaErrors.FaseSemChamadas()), .. doNumero]);
    }

    private async Task<Result<PropostaDaChamada>> MontarPeloResultadoAsync(
        PedidoDaProposta pedido, FaseNaVersaoVigente fase, FieldError[] doNumero, DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        DefinitivoPublicado definitivo = await classificacoes
            .LerAsync(pedido.ProcessoSeletivoId, cancellationToken)
            .ConfigureAwait(false);
        // Sem número válido não há chamada de que perguntar se depende da lista de espera.
        FieldError[] daEspera = doNumero.Length == 0
            ? await RecusasDaEsperaAsync(pedido, instante, cancellationToken).ConfigureAwait(false)
            : [];
        FieldError[] recusas = [.. doNumero, .. RecusasDoDefinitivo(definitivo.Situacao), .. daEspera];

        return recusas.Length > 0
            ? Result<PropostaDaChamada>.ValidationFailure(recusas)
            : Montar(pedido.Numero, fase, ClassificacaoDe(definitivo));
    }

    private async Task<FieldError[]> RecusasDaEsperaAsync(
        PedidoDaProposta pedido, DateTimeOffset instante, CancellationToken cancellationToken) =>
        pedido.Numero > 1 || await TemReservaAsync(pedido, instante, cancellationToken).ConfigureAwait(false)
            ? [new FieldError(null, ChamadaErrors.ListaDeEsperaIndisponivel())]
            : [];

    private async Task<bool> TemReservaAsync(
        PedidoDaProposta pedido, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        // Perguntar por uma vaga basta para saber se há reserva, o que não depende de o resultado já estar publicado.
        Result<long> reserva = await fases
            .PessoasDaReservaAsync(
                pedido.ProcessoSeletivoId, pedido.FaseId, instante, pedido.Numero, vagas: 1, cancellationToken)
            .ConfigureAwait(false);

        // A fase acabou de ser lida: deixar de encontrá-la é erro de programa.
        return reserva.IsSuccess
            ? reserva.Value > 0
            : throw new InvalidOperationException("A fase da chamada deixou de ser encontrada ao ler o cadastro de reserva.");
    }

    private static FieldError[] RecusasDoDefinitivo(SituacaoDoDefinitivo situacao) => situacao switch
    {
        SituacaoDoDefinitivo.ComCalculo => [],
        SituacaoDoDefinitivo.SemDefinitivo => [new FieldError(null, ChamadaErrors.ClassificacaoNaoPublicada())],
        SituacaoDoDefinitivo.SemCalculo => [new FieldError(null, ChamadaErrors.ClassificacaoSemCalculo())],
        _ => throw new InvalidOperationException("Situação desconhecida do resultado definitivo."),
    };

    private static ClassificacaoDefinitiva ClassificacaoDe(DefinitivoPublicado definitivo) =>
        definitivo.Classificacao
        ?? throw new InvalidOperationException("O resultado com cálculo veio sem a classificação.");

    private static Result<PropostaDaChamada> Montar(int numero, FaseNaVersaoVigente fase, ClassificacaoDefinitiva classificacao) =>
        classificacao.ClassificadosNasVagas.Count == 0
            ? Result<PropostaDaChamada>.ValidationFailure([new FieldError(null, ChamadaErrors.SemClassificadoNasVagas())])
            : Result<PropostaDaChamada>.Success(new PropostaDaChamada(
                numero, classificacao.AtoId, fase.VersaoConfiguracaoId, CursosDaProposta.De(fase.Ofertas, classificacao)));
}
