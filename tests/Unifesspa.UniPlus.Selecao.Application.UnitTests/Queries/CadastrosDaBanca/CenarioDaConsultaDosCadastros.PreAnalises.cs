namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>A consulta das pré-análises, sobre os mesmos envios e permissões da consulta dos cadastros.</summary>
internal sealed partial class CenarioDaConsultaDosCadastros
{
    internal PreAnalisesDoConvocado PreAnalisesDaConvocacao() => new(new(QuemLe(), Reader, Cadastros()), Reader);

    internal ConsultaDasPreAnalisesDoConvocado ConsultaDasPreAnalises() => new(PreAnalisesDaConvocacao(),
        ConferenciaDaDevolucaoDaPreAnalise(), new(Comprovantes), _relogio);

    internal ConferenciaDaDevolucaoDaPreAnalise ConferenciaDaDevolucaoDaPreAnalise() => new(SituacaoDaBanca(),
        new(Processo.Inscricoes), Avaliacoes, Designacoes, new(_convocacoes, Processo.Processos, Processo.Codecs), Cadastramento);
}
