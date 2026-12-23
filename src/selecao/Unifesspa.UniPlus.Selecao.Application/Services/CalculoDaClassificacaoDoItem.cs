namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cálculo registrado e se foi este pedido que o gravou.</summary>
public sealed record RegistroDaClassificacao(CalculoDaClassificacaoDto Calculo, bool Novo);

/// <summary>
/// Calcula a classificação para um item do edital e a registra. Quando nada do que o cálculo lê mudou desde o último, devolve o que já
/// existe, sem gravar. É o único caminho que registra um cálculo, seja quem for que o peça.
/// </summary>
/// <remarks>
/// Não autoriza e não trava: quem chama já decidiu a permissão e mantém, desde antes de ler a versão vigente, a trava do processo e a do
/// cálculo da classificação (<c>TravarParaCalcularAClassificacaoAsync</c>). A falha por inscrição alterada deixa o cálculo já salvo na
/// transação: quem chama precisa desfazê-la, e não só devolver a falha. Quem chama também não pode ter alteração própria pendente no
/// contexto, que é esvaziado depois de salvar.
/// </remarks>
public sealed class CalculoDaClassificacaoDoItem(ConferenciaDoCalculoDaClassificacao conferencia, LeituraDosCiclosDosItens ciclos,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, GravacaoDoCalculoDaClassificacao gravacao)
{
    /// <param name="produtoId">O item do edital, na versão dada.</param>
    /// <param name="autoria">Quem pediu o cálculo e o instante, lido depois das duas travas.</param>
    /// <returns>O cálculo, ou todas as causas que o impedem.</returns>
    internal async Task<Result<RegistroDaClassificacao>> CalcularAsync(
        Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente, AutoriaDoRegistro autoria, CancellationToken cancellationToken)
    {
        Result<CalculoConferido> conferido = await conferencia.ConferirAsync(
            processoSeletivoId, produtoId, vigente, autoria.RegistradoEm, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<RegistroDaClassificacao>.Failure(conferido.Error!);
        DomainError[] recusas = Recusas(conferido.Value!, vigente.Configuracao.Vagas);
        if (recusas.Length > 0) return Result<RegistroDaClassificacao>.ValidationFailure([.. recusas.Select(static recusa => new FieldError(null, recusa))]);
        Result<OcorrenciaDoItemDoEdital> item = await ItemAsync(processoSeletivoId, produtoId, vigente, cancellationToken).ConfigureAwait(false);
        return item.IsSuccess
            ? await RegistrarAsync(item.Value!, vigente, conferido.Value!, autoria, cancellationToken).ConfigureAwait(false)
            : Result<RegistroDaClassificacao>.Failure(item.Error!);
    }

    private static DomainError[] Recusas(CalculoConferido conferido, VagasDeclaradas vagas) =>
        [.. conferido.Recusas, .. RecusasDasPendenciasDoCalculo.Agrupar(conferido.Inscricoes?.Pendencias ?? [], vagas)];

    private async Task<Result<OcorrenciaDoItemDoEdital>> ItemAsync(
        Guid processoSeletivoId, Guid produtoId, ConfiguracaoVigente vigente, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(processoSeletivoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<OcorrenciaDoItemDoEdital>.Failure(lidos.Error!);
        string item = IdentidadeDoItemDoEdital.Dos(vigente.Configuracao.Cronograma.CronogramaFases, vigente.Configuracao.Avaliacao.Etapas)[produtoId].Chave;
        return Result<OcorrenciaDoItemDoEdital>.Success(OcorrenciaDoItemDoEdital.Criar(
            processoSeletivoId, item, lidos.Value!.CicloVigenteDe(OcorrenciaDaPublicacao.DoItem(item)).Numero));
    }

    private async Task<Result<RegistroDaClassificacao>> RegistrarAsync(OcorrenciaDoItemDoEdital item, ConfiguracaoVigente vigente,
        CalculoConferido conferido, AutoriaDoRegistro autoria, CancellationToken cancellationToken)
    {
        (ClassificacaoCalculada resultado, EntradasDoCalculo entradas) = conferido is { Inscricoes.Classificacao: { } calculada, Entradas: { } lidas }
            ? (calculada, lidas)
            : throw new InvalidOperationException("O cálculo sem recusa nem pendência veio sem a classificação ou sem as entradas dela.");
        string resumo = ResumoDasEntradas.De(vigente.VersaoConfiguracaoId, entradas.Pessoas);
        UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(item, cancellationToken).ConfigureAwait(false);
        if (ultimo is not null && string.Equals(ultimo.ResumoDasEntradas, resumo, StringComparison.Ordinal))
            return Result<RegistroDaClassificacao>.Success(new(Existente(item, ultimo, resultado), Novo: false));
        IdentificacaoDasEntradas identificacao = new(vigente.VersaoConfiguracaoId, RegrasDoCalculoDaClassificacao.EtapaDoEnem(vigente.Configuracao.Avaliacao)!.Id, resumo);
        return await gravacao.GravarAsync(CalculoDaClassificacao.Registrar(item, (ultimo?.NumeroDoCalculo ?? 0) + 1, identificacao, resultado, autoria),
            TotaisDoCalculoDto.De(resultado), entradas.CalculadosAGravar, cancellationToken).ConfigureAwait(false);
    }

    // As entradas e a versão da forma de calcular são as mesmas: outro resultado quer dizer que a fórmula mudou sem a versão subir.
    private static CalculoDaClassificacaoDto Existente(OcorrenciaDoItemDoEdital item, UltimoCalculoDaClassificacao ultimo, ClassificacaoCalculada resultado) =>
        string.Equals(ultimo.ResumoDoResultado, ResumoDoResultado.De(resultado), StringComparison.Ordinal)
            ? new(ultimo.Id, item.CicloDoItem, ultimo.NumeroDoCalculo, CodigoComRotulo<SituacaoDoCalculo>.De(ultimo.Situacao), ultimo.CalculadoEm, TotaisDoCalculoDto.De(resultado))
            : throw new InvalidOperationException($"O cálculo {ultimo.Id} deu outro resultado com as mesmas entradas: a forma de calcular mudou sem mudar {nameof(VersaoDoCalculoDaClassificacao)}.");
}
