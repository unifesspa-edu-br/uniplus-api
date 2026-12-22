namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As consequências da falta de envio declaradas nos formulários. O pedido de isenção é facultativo, e quem não se
/// inscreve não chega a ter o que perder: nesses formulários só cabe a consequência sem efeito no resultado, e essa restrição é a única causa deles, sem as
/// causas das demais famílias. Nos outros, a declaração é conferida como a das exigências: o acréscimo só se o
/// processo o oferece, e a modalidade só se há modalidade em questão, entendida como a que as exigências de documento
/// do formulário alcançam. A posição de cada formulário no caminho é a oficial.
/// </summary>
internal static class ConsequenciasDosFormularios
{
    private const string ListaDosFormularios = "formularios";

    internal static IEnumerable<FieldError> Facultativos(ConfiguracaoDeclarada configuracao) =>
        Declarados(configuracao).Where(par => Facultativo(par.Formulario) && ConsequenciaDaFaltaDeEnvioMudaOResultado(par.Formulario)).Select(par => Recusa(
            par, FormularioProcessoErrorCodes.ConsequenciaEmFormularioFacultativo, "é facultativo"));

    internal static IEnumerable<FieldError> DaInscricao(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        Declarados(configuracao).Where(par => !Facultativo(par.Formulario) && ColetaInscricao(cronograma, par.Formulario) && ConsequenciaDaFaltaDeEnvioMudaOResultado(par.Formulario)).Select(par => Recusa(
            par, FormularioProcessoErrorCodes.ConsequenciaEmFormularioDaInscricao, "coleta a inscrição"));

    internal static IEnumerable<FieldError> Acrescimo(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        Avaliaveis(configuracao, cronograma).Where(par => CoerenciaDaConsequenciaDoDescumprimento.AcrescimoNaoOferecido(configuracao, par.Formulario.ConsequenciaDaFaltaDeEnvio))
            .Select(par => CoerenciaDaConsequenciaDoDescumprimento.Acrescimo(par.Caminho, $"O formulário '{par.Formulario.Codigo.Valor}'"));

    internal static IEnumerable<FieldError> SemModalidade(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados, CronogramaDoProcesso cronograma) =>
        ComRetirada(configuracao, cronograma).Where(par => CoerenciaDaConsequenciaDoDescumprimento.SemModalidade(configuracao, modalidade => Alcanca(configuracao, par.Formulario, modalidade, dados)))
            .Select(par => CoerenciaDaConsequenciaDoDescumprimento.SemModalidade(par.Caminho));

    internal static IEnumerable<FieldError> SemAmpla(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados, CronogramaDoProcesso cronograma) =>
        ComRetirada(configuracao, cronograma).Where(par => CoerenciaDaConsequenciaDoDescumprimento.SemAmpla(configuracao, modalidade => Alcanca(configuracao, par.Formulario, modalidade, dados)))
            .Select(par => CoerenciaDaConsequenciaDoDescumprimento.SemAmpla(par.Caminho));

    internal static IEnumerable<EliminacaoDeclarada> Eliminacoes(ConfiguracaoDeclarada configuracao, DadosDeModalidade dados, CronogramaDoProcesso cronograma) =>
        ComAConsequencia(ConsequenciaDoDescumprimento.EliminaDoProcesso, configuracao, cronograma)
            .Select(par => new EliminacaoDeclarada(
                $"A falta de envio do formulário \"{par.Formulario.Titulo ?? par.Formulario.Codigo.Valor}\" elimina do processo",
                "os documentos dele só são pedidos",
                modalidade => Alcanca(configuracao, par.Formulario, modalidade, dados)));

    private static IEnumerable<(FormularioProcesso Formulario, string Caminho)> Declarados(ConfiguracaoDeclarada configuracao)
    {
        FormularioProcesso[] formularios = [.. OrdemDaConfiguracao.Formularios(configuracao.Coleta.Formularios)];
        return configuracao.Origem.NaOrdemDeOrigem(ListaDosFormularios, formularios.Length)
            .Select(indice => (Formulario: formularios[indice], Caminho: $"{ListaDosFormularios}[{indice}].{LeituraDaConsequenciaDaFaltaDeEnvio.Campo}"))
            .Where(par => par.Formulario.ConsequenciaDaFaltaDeEnvio is not null && !CoerenciaDaConsequenciaDoDescumprimento.Recusada(configuracao, par.Caminho));
    }

    /// <summary>As fases recusadas que impedem conferir a consequência declarada por um formulário.</summary>
    internal static IReadOnlyList<FaseOuEtapaCitada> FasesRecusadasQueImpedemConferirConsequencias(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        Declarados(configuracao).Any(par => FaseSemJulgar(cronograma, par.Formulario)) ? cronograma.FasesRecusadasPelaLeitura : [];

    private static IEnumerable<(FormularioProcesso Formulario, string Caminho)> Avaliaveis(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        Declarados(configuracao).Where(par => !Facultativo(par.Formulario) && !ColetaInscricao(cronograma, par.Formulario) && !FaseSemJulgar(cronograma, par.Formulario));

    // O facultativo é julgado sem a fase porque sua consequência não pode mudar o resultado.
    private static bool FaseSemJulgar(CronogramaDoProcesso cronograma, FormularioProcesso formulario) =>
        formulario.Obrigatorio && cronograma.FaseSemJulgar(formulario.FaseId);

    private static IEnumerable<(FormularioProcesso Formulario, string Caminho)> ComRetirada(ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        ComAConsequencia(ConsequenciaDoDescumprimento.RetiraAModalidade, configuracao, cronograma);

    private static IEnumerable<(FormularioProcesso Formulario, string Caminho)> ComAConsequencia(ConsequenciaDoDescumprimento consequencia, ConfiguracaoDeclarada configuracao, CronogramaDoProcesso cronograma) =>
        Avaliaveis(configuracao, cronograma).Where(par => par.Formulario.ConsequenciaDaFaltaDeEnvio == consequencia
            && !CoerenciaDaConsequenciaDoDescumprimento.Recusada(configuracao, "distribuicaoVagas")
            && !CoerenciaDaConsequenciaDoDescumprimento.Recusada(configuracao, "documentosExigidos"));

    private static bool Alcanca(ConfiguracaoDeclarada configuracao, FormularioProcesso formulario, string modalidade, DadosDeModalidade dados) =>
        configuracao.Exigencias.DocumentosExigidos.Any(exigencia => exigencia.FormularioCodigo == formulario.Codigo && exigencia.PodeAlcancarModalidade(modalidade, dados));

    // O formulário facultativo, como o pedido de isenção da taxa, o candidato o envia se quiser.
    private static bool Facultativo(FormularioProcesso formulario) => !formulario.Obrigatorio;

    private static bool ColetaInscricao(CronogramaDoProcesso cronograma, FormularioProcesso formulario) =>
        cronograma.FaseColetaInscricao(formulario.FaseId);

    private static bool ConsequenciaDaFaltaDeEnvioMudaOResultado(FormularioProcesso formulario) =>
        formulario.ConsequenciaDaFaltaDeEnvio is { } consequencia && consequencia.MudaOResultado();

    private static FieldError Recusa((FormularioProcesso Formulario, string Caminho) par, string codigo, string motivo) =>
        new(par.Caminho, new DomainError(codigo, $"O formulário '{par.Formulario.Codigo.Valor}' {motivo}, e a consequência declarada para a falta de envio dele muda o resultado. Declare «{ConsequenciaDoDescumprimento.SemEfeitoNoResultado.Rotulo()}» ou retire a consequência."));
}
