namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As transições que congelam uma versão a partir de um <see cref="CenarioDeCongelamento"/>: cada
/// chamada monta o pedido e delega ao agregado, sem validar nada além do que o agregado valida.
/// </summary>
internal static class CongelamentoDeTeste
{
    public static Result<VersaoConfiguracao> Publicar(this ProcessoSeletivo processo, CenarioDeCongelamento cenario) =>
        processo.Publicar(cenario, processo.Declaracao(), CadastrosDe(processo, cenario));

    public static Result<VersaoConfiguracao> Publicar(
        this ProcessoSeletivo processo, CenarioDeCongelamento cenario, ConfiguracaoDeclarada declaracao, CadastrosDaConfiguracao cadastros) =>
        Congelar(
            processo,
            TransicoesDaVersao.ConferirEstadoParaPublicar(processo.Situacao),
            (declaracao, cadastros),
            configuracao => processo.Publicar(Pedido(cenario, configuracao)));

    public static Result<VersaoConfiguracao> Retificar(
        this ProcessoSeletivo processo, CenarioDeCongelamento cenario, VersaoConfiguracao versaoAtual, string motivo) =>
        processo.Retificar(cenario, processo.Declaracao(), CadastrosDe(processo, cenario), versaoAtual, motivo);

    public static Result<VersaoConfiguracao> Retificar(
        this ProcessoSeletivo processo, CenarioDeCongelamento cenario, ConfiguracaoDeclarada declaracao, CadastrosDaConfiguracao cadastros,
        VersaoConfiguracao versaoAtual, string motivo) =>
        Congelar(
            processo,
            TransicoesDaVersao.ConferirEstadoParaRetificar(processo.Id, processo.Situacao, versaoAtual, motivo),
            (declaracao, cadastros),
            configuracao => processo.Retificar(Pedido(cenario, configuracao), versaoAtual, motivo));

    // A ordem do congelamento: a conferência do estado da transição, depois a da configuração, e só então a transição, que
    // recebe a configuração apta.
    private static Result<VersaoConfiguracao> Congelar(
        ProcessoSeletivo processo,
        Result doEstado,
        (ConfiguracaoDeclarada Declaracao, CadastrosDaConfiguracao Cadastros) conferida,
        Func<ConfiguracaoAptaACongelar, Result<VersaoConfiguracao>> transicao)
    {
        if (doEstado.IsFailure)
        {
            return Result<VersaoConfiguracao>.ValidationFailure(doEstado.Errors);
        }

        Result<ConfiguracaoAptaACongelar> daConfiguracao = ConfiguracaoAptaACongelar.Conferir(processo.Id, conferida.Declaracao, conferida.Cadastros);

        return daConfiguracao.IsFailure
            ? Result<VersaoConfiguracao>.ValidationFailure(daConfiguracao.Errors)
            : transicao(daConfiguracao.Value!);
    }

    private static CadastrosDaConfiguracao CadastrosDe(ProcessoSeletivo processo, CenarioDeCongelamento cenario) =>
        CadastrosDeTeste.Com(cenario.Contagem, cenario.DadosDeModalidade, cenario.TiposDeAtoUnicos ?? TiposDeAtoUnicosDeTeste.Do(processo), cenario.Corretores ?? CorretoresDeTeste.DoProcesso(processo), motivosEscolhidos: cenario.MotivosEscolhidos ?? MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo, cenario.RegraAusenteDoCatalogo);

    private static PedidoDeCongelamento Pedido(CenarioDeCongelamento cenario, ConfiguracaoAptaACongelar configuracao) =>
        new()
        {
            Dados = cenario.Dados,
            Documento = cenario.Documento,
            AtorUsuarioContaId = cenario.AtorUsuarioContaId,
            Instante = cenario.Relogio.GetUtcNow(),
            ConfiguracaoApta = configuracao,
        };
}
