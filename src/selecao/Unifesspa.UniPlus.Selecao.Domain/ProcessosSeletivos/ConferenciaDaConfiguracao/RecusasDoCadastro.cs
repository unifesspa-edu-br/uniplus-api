namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Reúne as recusas do cadastro na ordem das conferências.</summary>
internal sealed record RecusasDoCadastro(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> dadosParaOpcoes, MotivosEscolhidos motivos)
{
    internal IReadOnlyList<FieldError> Conferir()
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem);
        return
        [
            .. RegrasDaCriacao.Recusas(configuracao),
            .. DeclaracoesObrigatoriasDasBancas.Conferir(configuracao),
            .. CausasQueImpedemCongelar.Declaracoes(configuracao.Origem, cronograma, etapas),
            .. ConferenciaDasOpcoesAoCongelar.Declaracoes(configuracao, dadosParaOpcoes),
            .. CausasQueImpedemCongelar.ConjuntoDoCadastro(configuracao, cronograma, etapas, PrecedenciasDosCadastros.NaoLidas),
            .. ConferenciaDasOpcoesAoCongelar.Conjunto(configuracao, dadosParaOpcoes),
            .. motivos.Desativados(LugaresDaDecisao.Da(configuracao)),
        ];
    }
}
