namespace Unifesspa.UniPlus.Ingresso.Domain.Entities;

using Enums;

using Errors;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

using ValueObjects;

public sealed class Chamada : SoftDeletableEntity, IAuditableEntity
{
    public Guid ProcessoSeletivoId { get; private set; }
    public ChaveLocal FaseChave { get; private set; }
    public Guid VersaoConfiguracaoId { get; private set; }
    public int Numero { get; private set; }
    public StatusChamada Status { get; private set; }
    public DateTimeOffset DataPublicacao { get; private set; }
    public PeriodoDeEnvio PeriodoDeEnvio { get; private set; } = null!;
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    private readonly List<Convocacao> _convocacoes = [];
    public IReadOnlyCollection<Convocacao> Convocacoes => _convocacoes.AsReadOnly();

    private Chamada() { }

    private Chamada(
        Guid processoSeletivoId,
        ChaveLocal faseChave,
        Guid versaoConfiguracaoId,
        int numero,
        PeriodoDeEnvio periodoDeEnvio,
        DateTimeOffset dataPublicacao)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentException.ThrowIfNullOrEmpty(faseChave.Valor, nameof(faseChave));

        ProcessoSeletivoId = processoSeletivoId;
        FaseChave = faseChave;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        Numero = numero;
        Status = StatusChamada.Agendada;
        DataPublicacao = dataPublicacao;
        PeriodoDeEnvio = periodoDeEnvio;
    }

    public static Result<Chamada> Criar(
        Guid processoSeletivoId,
        ChaveLocal faseChave,
        Guid versaoConfiguracaoId,
        int numero,
        DateTimeOffset inicioDoEnvio,
        DateTimeOffset fimDoEnvio,
        DateTimeOffset dataPublicacao)
    {
        DateTimeOffset publicacao = dataPublicacao.ToUniversalTime().TruncadoEmMicrossegundos();
        Result<PeriodoDeEnvio> periodo = PeriodoDeEnvio.Criar(inicioDoEnvio, fimDoEnvio);
        List<FieldError> recusas = [.. RecusasDoNumero(numero), .. RecusasDoPeriodo(periodo, publicacao)];

        return recusas.Count > 0
            ? Result<Chamada>.ValidationFailure(recusas)
            : Result<Chamada>.Success(new Chamada(processoSeletivoId, faseChave, versaoConfiguracaoId, numero, periodo.Value!, publicacao));
    }

    public Convocacao Convocar(Guid inscricaoId, int posicao, GrupoDeVagasDeOrigem grupoDeVagasDeOrigem)
    {
        // A lista de convocados recusa a repetição antes: chegar aqui com ela é erro de programa.
        if (_convocacoes.Any(item => item.InscricaoId == inscricaoId && !item.IsDeleted))
        {
            throw new InvalidOperationException("Cada inscrição aparece uma só vez na chamada.");
        }

        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(Id, Numero, _convocacoes.Count + 1, DataPublicacao);
        Convocacao convocacao = Convocacao.Criar(Id, inscricaoId, protocolo, posicao, grupoDeVagasDeOrigem);
        _convocacoes.Add(convocacao);
        return convocacao;
    }

    private static IEnumerable<FieldError> RecusasDoNumero(int numero) => numero < 1
        ? [new FieldError("numero", new DomainError(ChamadaErrorCodes.NumeroInvalido, "O número da chamada começa em 1."))]
        : [];

    private static IEnumerable<FieldError> RecusasDoPeriodo(Result<PeriodoDeEnvio> periodo, DateTimeOffset publicacao)
    {
        if (periodo.IsFailure)
        {
            return [new FieldError("fimDoEnvio", periodo.Error!)];
        }

        return periodo.Value!.Fim > publicacao
            ? []
            : [new FieldError("fimDoEnvio", new DomainError(
                ChamadaErrorCodes.PeriodoInvalido, "O fim do período de envio precisa ser posterior à publicação da chamada."))];
    }

    public void Iniciar() => Status = StatusChamada.EmAndamento;

    public void Concluir() => Status = StatusChamada.Concluida;
}
