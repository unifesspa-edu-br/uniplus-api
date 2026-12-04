namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Termos;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AceitarTermoDeConfidencialidadeNoUsoCommandHandler
{
    public static async Task<Result<AceiteDoTermoNoUsoDto>> Handle(
        AceitarTermoDeConfidencialidadeNoUsoCommand command, ITermoDeConfidencialidadeRepository termos,
        IConcessoesAtivasDoSujeito concessoes, IUserContext usuario, IUnitOfWork unidade, TimeProvider relogio, CancellationToken cancellationToken)
    {
        Validar(command, termos, concessoes, unidade, relogio);
        Identidade? pessoa = IdentidadeDoToken.De(usuario);
        if (pessoa is null)
        {
            return Result<AceiteDoTermoNoUsoDto>.Failure(TermoHandlerErros.AutorNaoIdentificado());
        }
        if (await termos.ObterVersaoAsync(command.VersaoId, cancellationToken).ConfigureAwait(false) is null)
        {
            return Result<AceiteDoTermoNoUsoDto>.Failure(TermoHandlerErros.VersaoNaoEncontrada());
        }
        return await AceitarAsync(command, termos, concessoes, unidade, pessoa, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
    }

    private static void Validar(AceitarTermoDeConfidencialidadeNoUsoCommand command, ITermoDeConfidencialidadeRepository termos,
        IConcessoesAtivasDoSujeito concessoes, IUnitOfWork unidade, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(concessoes);
        ArgumentNullException.ThrowIfNull(unidade);
        ArgumentNullException.ThrowIfNull(relogio);
    }

    private static async Task<Result<AceiteDoTermoNoUsoDto>> AceitarAsync(
        AceitarTermoDeConfidencialidadeNoUsoCommand command, ITermoDeConfidencialidadeRepository termos,
        IConcessoesAtivasDoSujeito concessoes, IUnitOfWork unidade, Identidade pessoa, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        (TermoDeConfidencialidade termo, VersaoDoTermoDeConfidencialidade? vigente) = await termos.ObterParaPublicarAsync(cancellationToken).ConfigureAwait(false);
        UsuarioRef sujeito = UsuarioRef.From(pessoa.Emissor, pessoa.ContaId).Value!;
        IReadOnlyList<ConcessaoAtiva> lidas = await concessoes.ListarAsync(sujeito, cancellationToken).ConfigureAwait(false);
        Guid[] pendentes = [.. lidas.Where(c => c.AguardaAceiteDoTermo && c.VigenteEm(agora)).Select(static c => c.ConcessaoId)];
        Result<AceiteDoTermoDeConfidencialidade> resultado = termo.AceitarNoUso(vigente, command.VersaoId, pessoa, pendentes, agora);
        if (resultado.IsFailure)
        {
            return Result<AceiteDoTermoNoUsoDto>.Failure(resultado.Error!);
        }
        return await GravarAsync(termos, unidade, resultado.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<AceiteDoTermoNoUsoDto>> GravarAsync(
        ITermoDeConfidencialidadeRepository termos, IUnitOfWork unidade, AceiteDoTermoDeConfidencialidade aceite, CancellationToken cancellationToken)
    {
        await termos.AdicionarAceiteAsync(aceite, cancellationToken).ConfigureAwait(false);
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result<AceiteDoTermoNoUsoDto>.Success(new(aceite.Id, aceite.AceitoEm, aceite.VersaoDoTermoDeConfidencialidadeId,
                aceite.Numero, aceite.Resumo, aceite.ConcessoesCobertas));
        }
        catch (Exception ex) when (ViolacoesDeGravacao.ViolaIndiceUnico(ex, "ux_aceites_do_termo_uso"))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<AceiteDoTermoNoUsoDto>.Failure(new DomainError(TermoErrorCodes.SemAceitePendente,
                "Você já aceitou a versão exigida do Termo de Confidencialidade e Responsabilidade, ou não tem perfil que o exija. Nada foi registrado."));
        }
    }
}
