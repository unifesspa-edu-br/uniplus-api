namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;

internal static class DadoCandidatoMapping
{
    /// <summary>Os dados que as regras padrão do dado citam em condição.</summary>
    public static IEnumerable<string> DadosCitadosNasRegrasPadrao(this DadoCandidato dado)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return dado.RegrasPadrao.SelectMany(static r => r.Quando.DadosCitados);
    }

    public static DadoDeManutencaoDto ToDto(this DadoCandidato dado, QuantidadesDosDadosCitados quantidades)
    {
        ArgumentNullException.ThrowIfNull(dado);
        return new DadoDeManutencaoDto(DadoDe(dado, quantidades), OperadoresAdmitidosDoDado.De(dado));
    }

    private static DadoCandidatoDto DadoDe(DadoCandidato dado, QuantidadesDosDadosCitados quantidades) => new(
        dado.Id,
        dado.Codigo,
        DescritivoDe(dado),
        DefinicaoDe(dado),
        [.. dado.RegrasPadrao.Select(r => new RegraPadraoDto(r.Contribui, r.Quando.ToDto(quantidades)))],
        dado.SemeadoPeloSistema,
        dado.Ativo);

    private static DescritivoDoDadoDto DescritivoDe(DadoCandidato dado) => new(
        dado.Nome,
        dado.Descricao,
        dado.ComponenteExibicao is { } componente ? CodigoComRotulo<ComponenteDeExibicao>.De(componente) : null);

    private static DefinicaoDoDadoDto DefinicaoDe(DadoCandidato dado) => new(
        CodigoComRotulo<TipoDoDado>.De(dado.Dominio),
        CodigoComRotulo<QuantidadeDeValores>.De(dado.Cardinalidade),
        CodigoComRotulo<EscopoDado>.De(dado.Escopo),
        dado.Formato is { } formato ? CodigoComRotulo<FormatoTexto>.De(formato) : null,
        ValoresDe(dado),
        new ResolucaoDoDadoDto(CodigoComRotulo<OrigemDado>.De(dado.Origem), dado.PontoResolucao, dado.Binding),
        ProtecaoDe(dado));

    private static ValoresDoDadoDto ValoresDe(DadoCandidato dado) => new(
        dado.FonteValores is { } fonte ? CodigoComRotulo<FonteValoresDado>.De(fonte) : null,
        [.. dado.ValoresDominioDeclarados
            .OrderBy(static v => v.Ordem)
            .ThenBy(static v => v.Codigo, StringComparer.Ordinal)
            .Select(static v => new DadoValorDominioDto(v.Codigo, v.Descricao, v.Ordem, v.Ativo, v.Orientacao))]);

    private static ProtecaoDoDadoDto ProtecaoDe(DadoCandidato dado) => new(
        CodigoComRotulo<ClassificacaoDeProtecao>.De(dado.ClassificacaoProtecao),
        dado.FinalidadeTratamento,
        CodigoComRotulo<HipoteseLegalTratamento>.De(dado.HipoteseLegal),
        dado.Aprovacao.ToDto());
}
