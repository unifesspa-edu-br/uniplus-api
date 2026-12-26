namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Escreve no envelope as declarações opcionais que a banca pode ter: a distribuição dos cadastros, a sessão, a liberação da declaração de participação, as modalidades atendidas e os itens de conferência.</summary>
internal static class DeclaracoesOpcionaisDaBancaNoEnvelope
{
    internal static void Escrever(JsonObject item, BancaRequerida banca, ConferenciaDaBancaDeclarada conferencia)
    {
        DistribuicaoDaBancaNoEnvelope.Escrever(item, banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores);
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(item, banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data);
        ConferenciaDaBancaNoEnvelope.Escrever(item, conferencia.Modalidades is not null, conferencia.Modalidades ?? [], conferencia.Itens);
        ImpedimentoDeQuemAvaliouNoEnvelope.Escrever(item, banca.ImpedeQuemAvaliouDeJulgarORecurso);
        item["criterioDeAtribuicaoDoRecurso"] = banca.Distribuicao.CriterioDeAtribuicaoDoRecurso?.Codigo();
        item["presidenciaPodeRedesignarAnalise"] = banca.PresidenciaPodeRedesignarAnalise;
        item["presidenciaPodeRedesignarRecurso"] = banca.PresidenciaPodeRedesignarRecurso;
        item["bancaQueJulgaORecurso"] = banca.BancaQueJulgaORecurso?.Codigo();
    }

    internal static void Escrever(JsonObject item, BancaDaEtapa banca, ConferenciaDaBancaDeclarada conferencia)
    {
        DistribuicaoDaBancaNoEnvelope.Escrever(item, banca.Distribuicao.LimiteDeCadastrosPorAvaliador, banca.Distribuicao.FormaDeAtribuicaoAosAvaliadores);
        SessaoELiberacaoDaBancaNoEnvelope.Escrever(item, banca.Sessao?.Forma, banca.Sessao?.Local, banca.Sessao?.EnderecoInstitucional, banca.Liberacao?.Data);
        ConferenciaDaBancaNoEnvelope.Escrever(item, conferencia.Modalidades is not null, conferencia.Modalidades ?? [], conferencia.Itens);
        ImpedimentoDeQuemAvaliouNoEnvelope.Escrever(item, banca.ImpedeQuemAvaliouDeJulgarORecurso);
        item["criterioDeAtribuicaoDoRecurso"] = banca.Distribuicao.CriterioDeAtribuicaoDoRecurso?.Codigo();
        item["presidenciaPodeRedesignarAnalise"] = banca.PresidenciaPodeRedesignarAnalise;
        item["presidenciaPodeRedesignarRecurso"] = banca.PresidenciaPodeRedesignarRecurso;
        item["bancaQueJulgaORecurso"] = banca.BancaQueJulgaORecurso?.Codigo();
    }
}
