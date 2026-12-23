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

    /// <summary>
    /// O ato do resultado de onde a lista de convocados saiu. Vazio nas chamadas publicadas quando a lista ainda era
    /// informada por quem publicava.
    /// </summary>
    public Guid? AtoDaClassificacaoId { get; private set; }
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
        DateTimeOffset publicacao = ComoOBancoGuarda(dataPublicacao);
        Result<PeriodoDeEnvio> periodo = PeriodoDeEnvio.Criar(inicioDoEnvio, fimDoEnvio);
        List<FieldError> recusas = [.. RecusasDoNumero(numero), .. RecusasDoPeriodo(periodo, publicacao)];

        return recusas.Count > 0
            ? Result<Chamada>.ValidationFailure(recusas)
            : Result<Chamada>.Success(new Chamada(processoSeletivoId, faseChave, versaoConfiguracaoId, numero, periodo.Value!, publicacao));
    }

    /// <summary>Guarda o ato do resultado de onde a lista de convocados saiu.</summary>
    public void RegistrarAtoDaClassificacao(Guid atoDaClassificacaoId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(atoDaClassificacaoId, Guid.Empty);
        AtoDaClassificacaoId = atoDaClassificacaoId;
    }

    public Convocacao Convocar(
        Guid inscricaoId, int posicao, GrupoDeVagasDeOrigem grupoDeVagasDeOrigem, TipoDaConvocacao tipo)
    {
        // O resultado dá no máximo uma vaga por inscrição no processo: chegar aqui com repetição é erro de programa.
        if (_convocacoes.Any(item => item.InscricaoId == inscricaoId && !item.IsDeleted))
        {
            throw new InvalidOperationException("Cada inscrição aparece uma só vez na chamada.");
        }

        ProtocoloConvocacao protocolo = ProtocoloConvocacao.Gerar(Id, Numero, _convocacoes.Count + 1, DataPublicacao);
        Convocacao convocacao = Convocacao.Criar(Id, inscricaoId, protocolo, posicao, grupoDeVagasDeOrigem, tipo);
        _convocacoes.Add(convocacao);
        return convocacao;
    }

    private static DateTimeOffset ComoOBancoGuarda(DateTimeOffset instante) =>
        instante.ToUniversalTime().TruncadoEmMicrossegundos();

    /// <summary>O que há de errado com o número de uma chamada, antes mesmo de ela existir.</summary>
    public static IEnumerable<FieldError> RecusasDoNumero(int numero) => numero < 1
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

    /// <summary>
    /// Adia o fim do envio: o envio que já terminou não se reabre, e o novo fim só pode ser posterior ao atual.
    /// </summary>
    public Result<ProrrogacaoDaChamada> Prorrogar(
        DateTimeOffset novoFim, string? motivo, string prorrogadoPor, string? prorrogadoPorNome, DateTimeOffset agora)
    {
        DateTimeOffset instante = ComoOBancoGuarda(agora);
        DateTimeOffset fimNovo = ComoOBancoGuarda(novoFim);
        MotivoInformado? informado = MotivoInformado.Normalizar(motivo);
        List<FieldError> recusas = [.. RecusasDoNovoFim(fimNovo, instante), .. RecusasDoMotivo(informado)];
        return recusas.Count > 0
            ? Result<ProrrogacaoDaChamada>.ValidationFailure(recusas)
            : Adiar(ProrrogacaoDaChamada.Registrar(
                Id, PeriodoDeEnvio.Fim, fimNovo, informado!, prorrogadoPor, prorrogadoPorNome, instante));
    }

    private Result<ProrrogacaoDaChamada> Adiar(ProrrogacaoDaChamada registro)
    {
        PeriodoDeEnvio = PeriodoDeEnvio.Criar(PeriodoDeEnvio.Inicio, registro.FimNovo).Value!;
        return Result<ProrrogacaoDaChamada>.Success(registro);
    }

    private IEnumerable<FieldError> RecusasDoNovoFim(DateTimeOffset fimNovo, DateTimeOffset instante)
    {
        if (instante >= PeriodoDeEnvio.Fim)
        {
            yield return new FieldError(null, new DomainError(
                ChamadaErrorCodes.EnvioEncerrado, "O envio desta chamada já terminou, e um prazo encerrado não se reabre."));
        }

        if (fimNovo <= PeriodoDeEnvio.Fim)
        {
            yield return new FieldError("fimDoEnvio", new DomainError(
                ChamadaErrorCodes.NovoFimInvalido, "O novo fim do envio precisa ser posterior ao fim atual."));
        }
    }

    private static IEnumerable<FieldError> RecusasDoMotivo(MotivoInformado? motivo) => motivo is not null
        ? []
        : [new FieldError("motivo", new DomainError(
            ChamadaErrorCodes.MotivoDaProrrogacaoInvalido,
            $"Informe o motivo do adiamento, com até {MotivoInformado.MaximoDeCaracteres} caracteres."))];

    public void Iniciar() => Status = StatusChamada.EmAndamento;

    public void Concluir() => Status = StatusChamada.Concluida;
}
