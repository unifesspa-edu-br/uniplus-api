namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>Um registro de voto guardado em memória, com o que a votação manda acrescentar.</summary>
internal sealed class RegistroDeVotoDeTeste(RegistroDeVotoNovo novo) : IRegistroDeVoto
{
    public Guid LugarId => novo.Lugar.LugarId;
    public int NumeroNoLugar => novo.NumeroNoLugar;
    public Guid DesignacaoDeQuemVotouId => novo.Lugar.DesignacaoDeQuemVotaId;
    public FuncaoNaBanca FuncaoDoVoto => novo.Lugar.FuncaoDoVoto;
    public bool DeixouOLugar => novo.Sentido is null;
    public SentidoDoMotivo? Sentido => novo.Sentido;
    public string RegistradoPorEmissor => novo.Pessoa.Emissor;
    public string RegistradoPorContaId => novo.Pessoa.ContaId;
    public DateTimeOffset RegistradoEm => novo.Instante;
}
