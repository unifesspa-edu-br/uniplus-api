namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A definição do formulário de um código: troca o conteúdo do existente ou cria o novo, com os itens iniciais.</summary>
internal sealed record PlanoDoFormulario(FormularioProcesso Novo, FormularioProcesso? Existente, MudancaDaConfiguracao Mudanca) : IPlanoDaEdicao
{
    public void DeclararEnvio(RegrasDeEnvioDoFormulario envio)
    {
        Novo.DeclararConsequenciaDaFaltaDeEnvio(envio.ConsequenciaDaFalta);
        Novo.DeclararPrazoDeEnvio(envio.Prazo);
        Novo.DeclararEtapaProdutora(envio.EtapaProdutoraChave);
        Novo.DeclararEnvioComOCadastroEmAnalise(envio.PermiteEnviarComOCadastroEmAnalise);
    }

    public void AtualizarPartes() => Existente?.Substituir(Novo);
}
