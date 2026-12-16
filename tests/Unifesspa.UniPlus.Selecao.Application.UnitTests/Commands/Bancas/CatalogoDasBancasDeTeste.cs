namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.Bancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

internal static class CatalogoDasBancasDeTeste
{
    internal static DadoCandidatoView Renda() => new(
        Guid.NewGuid(), "renda", "Renda", "Renda", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Numerico),
        CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        null, "INSCRICAO", "CAMPO_FORMULARIO:renda", null, null, true,
        CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")),
        CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)),
        ProtecaoDoDadoDeTeste.Finalidade, true)
    { Dependencias = [] };

    internal static async Task<ModalidadesDaConvocacaoLidas> ModalidadesAsync()
    {
        ModalidadesDaConvocacaoLidas modalidades = new(CadastrosVivos.Modalidades());
        await modalidades.LerAsync([["AC"]], CancellationToken.None);
        return modalidades;
    }

    internal static ProcessoSeletivo Processo() => CenarioDoCronogramaDeFases.NovoProcessoEmRascunho();

    internal static LeituraMemoizada<ProcessoSeletivo, ContextoDoCatalogo> Catalogos() =>
        new((processo, _) => Task.FromResult<ContextoDoCatalogo?>(ContextoDoCatalogo.De(processo, [])));
}
