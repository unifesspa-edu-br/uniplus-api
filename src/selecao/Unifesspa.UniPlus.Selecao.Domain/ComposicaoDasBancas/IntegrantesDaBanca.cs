namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using AtuacaoDeTitular = AtuacaoEmBancaParalela.AtuacaoDeTitular;
using ContextoDosTitulares = AtuacaoEmBancaParalela.ContextoDosTitulares;

/// <summary>
/// Quem atua na banca cujos períodos de trabalho mudam, como titular ou como substituta, inclusive em data futura, e o que essas
/// pessoas fazem nas outras bancas.
/// </summary>
internal sealed record IntegrantesDaBanca(IReadOnlyList<AtuacaoDeTitular> NaBanca, ContextoDosTitulares NasOutras)
{
    /// <summary>
    /// Se, com os períodos informados no lugar dos atuais, alguém atuaria nesta banca e em outra paralela no mesmo horário. Repetir os
    /// períodos atuais não muda horário, e a resposta é não.
    /// </summary>
    internal bool TeriamHorarioCoincidente(IReadOnlyList<PeriodoDeTrabalho> informados)
    {
        Guid banca = NasOutras.Atual.BancaId;
        ContextoDosTitulares comOsInformados = NasOutras with { Horarios = NasOutras.Horarios.ComOsDaBanca(banca, informados) };
        return !NasOutras.Horarios.SaoOsDaBanca(banca, informados) && NaBanca.Any(integrante => AtuacaoEmBancaParalela.TitularEmOutraParalela(
            comOsInformados, integrante.Pessoa, integrante.Atuacao.Inicio, integrante.Atuacao.Fim));
    }
}
