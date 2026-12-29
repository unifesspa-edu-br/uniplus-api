namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Application.Abstractions.Storage;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

/// <summary>Abre o PDF do termo verificado, para quem cuida da pessoa e consulta documento sensível.</summary>
public sealed class ObterTermoDaPessoaQueryHandler(
    AcessoAsPortarias acesso,
    ITermoAssinadoDaBancaRepository termos,
    IArmazenamentoDosTermosDaBanca armazenamento,
    TimeProvider relogio)
{
    private const string NomeDoArquivo = "termo-de-confidencialidade.pdf";

    public async Task<Result<EnderecoDoTermoDto>> Handle(ObterTermoDaPessoaQuery consulta, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        Result<PessoaAberta> aberta = await acesso
            .AbrirPessoaAsync(consulta.ProcessoId, consulta.PortariaId, consulta.PessoaId, cancellationToken)
            .ConfigureAwait(false);
        if (aberta.IsFailure)
        {
            return Result<EnderecoDoTermoDto>.Failure(aberta.Error!);
        }

        return await EntregarAsync(consulta.ProcessoId, aberta.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnderecoDoTermoDto>> EntregarAsync(
        Guid processoId, PessoaAberta aberta, CancellationToken cancellationToken)
    {
        Result permitido = await acesso.ExigirDocumentoAsync(processoId, aberta, cancellationToken).ConfigureAwait(false);

        return permitido.IsFailure
            ? Result<EnderecoDoTermoDto>.Failure(permitido.Error!)
            : await AssinarAsync(aberta, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnderecoDoTermoDto>> AssinarAsync(PessoaAberta aberta, CancellationToken cancellationToken)
    {
        Result<string> chave = await ObterChaveConfirmadaAsync(aberta, cancellationToken).ConfigureAwait(false);
        return chave.IsFailure
            ? Result<EnderecoDoTermoDto>.Failure(chave.Error!)
            : await EmitirUrlAsync(chave.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<string>> ObterChaveConfirmadaAsync(PessoaAberta aberta, CancellationToken cancellationToken)
    {
        PessoaDaPortaria pessoa = aberta.Pessoa;
        TermoAssinadoDaBanca? termo = pessoa.TermoId is Guid id
            ? await termos.ObterAsync(id, cancellationToken).ConfigureAwait(false)
            : null;
        DomainError? recusa = aberta.Portaria.RecusaDoTermoDe(pessoa.Pessoa, termo);
        if (recusa is not null || termo?.ObjectKeyConfirmado is not { } chave)
        {
            return Result<string>.Failure(recusa ?? PortariaErrors.TermoAusente());
        }

        return Result<string>.Success(chave);
    }

    private async Task<Result<EnderecoDoTermoDto>> EmitirUrlAsync(string chave, CancellationToken cancellationToken)
    {
        if (!armazenamento.Disponivel)
        {
            return Result<EnderecoDoTermoDto>.Failure(PortariaErrors.ArmazenamentoDosTermosIndisponivel());
        }

        DateTimeOffset expiraEm = relogio.GetUtcNow().Add(PrazosDoArquivoEnviado.Leitura);
        string url = await armazenamento
            .GerarUrlDeLeituraAsync(chave, NomeDoArquivo, PrazosDoArquivoEnviado.Leitura, cancellationToken)
            .ConfigureAwait(false);

        return Result<EnderecoDoTermoDto>.Success(new(new Uri(url, UriKind.Absolute), expiraEm));
    }
}
