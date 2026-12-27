namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// A confirmação de interesse que uma inscrição enviou em uma chamada (UNI-REQ-0503). Guarda o prazo usado, que prova
/// qual período valia e aponta a versão da configuração da chamada. Não guarda nome nem CPF: a pessoa se identifica pela inscrição.
/// </summary>
public sealed class ManifestacaoDeInteresseRecebida : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid PrazoId { get; private init; }
    public NumeroDaChamada NumeroDaChamada { get; private init; } = null!;
    public string ConfirmadaPor { get; private init; } = null!;
    public DateTimeOffset ConfirmadaEm { get; private init; }

    private ManifestacaoDeInteresseRecebida() { }

    /// <param name="prazo">O prazo aberto no instante, de onde vêm o processo e a chamada.</param>
    /// <param name="confirmadaPor">O identificador da conta que confirmou.</param>
    /// <exception cref="ArgumentOutOfRangeException">Um identificador está vazio ou o instante está fora do prazo.</exception>
    public static ManifestacaoDeInteresseRecebida Registrar(
        PrazoDaManifestacaoDeInteresse prazo, Guid inscricaoId, string confirmadaPor, DateTimeOffset confirmadaEm)
    {
        ArgumentNullException.ThrowIfNull(prazo);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmadaPor);
        ArgumentOutOfRangeException.ThrowIfNotEqual(
            prazo.Periodo.PosicaoDe(confirmadaEm), PosicaoNaJanela.Dentro, nameof(confirmadaEm));

        return new(prazo, inscricaoId, confirmadaPor, confirmadaEm);
    }

    private ManifestacaoDeInteresseRecebida(
        PrazoDaManifestacaoDeInteresse prazo, Guid inscricaoId, string confirmadaPor, DateTimeOffset confirmadaEm)
    {
        ProcessoSeletivoId = prazo.ProcessoSeletivoId;
        PrazoId = prazo.Id;
        NumeroDaChamada = prazo.NumeroDaChamada;
        InscricaoId = inscricaoId;
        ConfirmadaPor = confirmadaPor;
        ConfirmadaEm = confirmadaEm;
    }
}
