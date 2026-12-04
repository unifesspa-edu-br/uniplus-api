namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.AceitesPendentes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ListarAceitesPendentesQueryHandler
{
    public static async Task<Result<IReadOnlyList<AceitePendenteDto>>> Handle(
        ListarAceitesPendentesQuery query, ITermoDeConfidencialidadeRepository termos,
        IConcessoesAtivasDoSujeito concessoes, IUserContext usuario, TimeProvider relogio, CancellationToken cancellationToken)
    {
        Validar(termos, concessoes, usuario, relogio);
        Result<UsuarioRef> pessoa = UsuarioRef.From(usuario.Issuer, usuario.UserId);
        if (pessoa.IsFailure)
        {
            return Result<IReadOnlyList<AceitePendenteDto>>.Failure(pessoa.Error!);
        }
        IReadOnlyList<ConcessaoAtiva> itens = await concessoes.ListarAsync(pessoa.Value!, cancellationToken).ConfigureAwait(false);
        VersaoDoTermoDeConfidencialidade? vigente = await termos.ObterVigenteAsync(cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<AceitePendenteDto>>.Success(Montar(itens, vigente, relogio.GetUtcNow()));
    }

    private static void Validar(ITermoDeConfidencialidadeRepository termos, IConcessoesAtivasDoSujeito concessoes, IUserContext usuario, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(concessoes);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(relogio);
    }

    private static IReadOnlyList<AceitePendenteDto> Montar(
        IReadOnlyList<ConcessaoAtiva> itens, VersaoDoTermoDeConfidencialidade? vigente, DateTimeOffset agora)
    {
        List<PerfilComAceitePendenteDto> perfis = [.. itens.Where(c => c.AguardaAceiteDoTermo && c.VigenteEm(agora))
            .Select(static c => new PerfilComAceitePendenteDto(c.ConcessaoId, c.PerfilId, c.PerfilNome))];
        return vigente is null || perfis.Count == 0 ? [] :
        [new AceitePendenteDto(CodigoComRotulo<TipoDeTermoPendente>.De(TipoDeTermoPendente.TermoDeConfidencialidade),
            TermoMapping.ToDto(vigente, vigente.Id), perfis)];
    }
}
