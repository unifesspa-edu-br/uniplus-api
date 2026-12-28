namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A portaria com as pessoas das análises que quem consulta alcança, cada leitura registrada antes da resposta.</summary>
public sealed class ObterPortariaQueryHandler(
    AcessoAsPortarias acesso, IPortariaDeDesignacaoRepository portarias, DetalheDaPortaria detalhe)
{
    public async Task<Result<PortariaNaRevisao>> Handle(ObterPortariaQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);

        Result<AnalisesComAcesso> alcancada = await acesso
            .AlcancarPortariaAsync(consulta.ProcessoId, consulta.PortariaId, cancellationToken).ConfigureAwait(false);

        return alcancada.IsFailure
            ? Result<PortariaNaRevisao>.Failure(alcancada.Error!)
            : await CarregarAsync(consulta, alcancada.Value!, cancellationToken).ConfigureAwait(false);
    }

    // A versão é lida antes do conteúdo: mudança no meio deixa o ETag velho, e a alteração seguinte é recusada.
    private async Task<Result<PortariaNaRevisao>> CarregarAsync(
        ObterPortariaQuery consulta, AnalisesComAcesso aberto, CancellationToken cancellationToken)
    {
        uint? versao = await portarias.ObterVersaoAsync(consulta.ProcessoId, consulta.PortariaId, cancellationToken)
            .ConfigureAwait(false);
        Result<PortariaAberta> aberta = await acesso
            .CarregarPortariaAsync(consulta.ProcessoId, consulta.PortariaId, aberto, cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure || versao is null)
        {
            return Result<PortariaNaRevisao>.Failure(aberta.IsFailure ? aberta.Error! : PortariaErrors.NaoEncontrada());
        }

        return await LerAsync(aberta.Value!, versao.Value, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PortariaNaRevisao>> LerAsync(PortariaAberta aberta, uint versao, CancellationToken cancellationToken)
    {
        PessoaDaPortaria[] visiveis = [.. aberta.Portaria.Pessoas.Where(p => aberta.Acesso.Permitidas.Contains(p.AnaliseId))];
        PortariaDto portaria = await detalhe.MontarAsync(aberta, visiveis, cancellationToken).ConfigureAwait(false);
        Result registrada = await acesso
            .RegistrarLeituraAsync(aberta.Portaria.ProcessoSeletivoId, aberta.Acesso, visiveis, cancellationToken)
            .ConfigureAwait(false);

        return registrada.IsFailure
            ? Result<PortariaNaRevisao>.Failure(registrada.Error!)
            : Result<PortariaNaRevisao>.Success(new(portaria, new RevisaoDoRegistro(versao)));
    }
}
