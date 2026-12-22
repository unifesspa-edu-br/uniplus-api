namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>A sessão e a declaração de participação da banca na resposta; nulas quando a banca não as declara.</summary>
internal static class ProjecaoDasDeclaracoesDaBanca
{
    internal static SessaoDaBancaDto? Sessao(SessaoDaBanca? sessao) =>
        Sessao(sessao?.Forma, sessao?.Local, sessao?.EnderecoInstitucional);

    internal static SessaoDaBancaDto? Sessao(string? forma, string? local, string? enderecoInstitucional) =>
        CatalogoDe<FormaDaSessao>.TentarObter(forma, out FormaDaSessao conhecida)
            ? new(CodigoComRotulo<FormaDaSessao>.De(conhecida), local, enderecoInstitucional)
            : null;

    internal static DeclaracaoDeParticipacaoDto? Declaracao(LiberacaoDaDeclaracaoDeParticipacao? liberacao) =>
        liberacao?.Data is { } data ? Declaracao(data) : null;

    internal static DeclaracaoDeParticipacaoDto Declaracao(DateTimeOffset data) => new(new LiberacaoDaDeclaracaoDto(data));

    internal static CodigoComRotulo<FormaDeAtribuicaoAosAvaliadores>? FormaDeAtribuicao(DistribuicaoDosCadastrosDaBanca distribuicao) =>
        distribuicao.FormaDeAtribuicaoAosAvaliadores is { } forma ? CodigoComRotulo<FormaDeAtribuicaoAosAvaliadores>.De(forma) : null;

    internal static CodigoComRotulo<CriterioDeAtribuicaoDoRecurso>? CriterioDeAtribuicaoDoRecurso(DistribuicaoDosCadastrosDaBanca distribuicao) =>
        distribuicao.CriterioDeAtribuicaoDoRecurso is { } criterio ? CodigoComRotulo<CriterioDeAtribuicaoDoRecurso>.De(criterio) : null;
}
