namespace Unifesspa.UniPlus.Configuracao.Application.Mappings;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

public static class TipoFaseMapping
{
    public static TipoFaseDto ToDto(this TipoFase fase)
    {
        ArgumentNullException.ThrowIfNull(fase);
        return new TipoFaseDto(
            fase.Id, fase.Codigo.Valor, fase.Nome, fase.Descricao,
            fase.Sinalizadores.AgrupaEtapas, fase.Sinalizadores.PermitePedidoDeReenvio,
            TipoFaseCatalogo.AdmiteAgruparEtapas(fase.Codigo.Valor),
            fase.BaseLegal, fase.Sinalizadores.ColetaInscricao, fase.Sinalizadores.ColetaSolicitacaoIsencao,
            fase.Sinalizadores.OrganizadaEmChamadas,
            CodigoComRotulo<OrigemDataFase>.De(fase.OrigemData),
            ParaDto(fase.UnidadeSugerida), fase.CreatedAt);
    }

    private static UnidadeSugeridaDto? ParaDto(UnidadeSugerida? unidade) =>
        unidade is null ? null : new UnidadeSugeridaDto(unidade.OrigemId, unidade.Sigla, unidade.Nome);
}
