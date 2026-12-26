namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record DeclaracoesDaBancaLidas(
    RegraDeDeliberacao? Regra, ConsequenciaDoDescumprimento? Consequencia,
    DistribuicaoDosCadastrosDaBanca? Distribuicao, SessaoELiberacaoDaBanca? SessaoELiberacao,
    ConferenciaDaBancaDeclarada Competencia, IReadOnlyList<RecusaDaParte> Recusas,
    bool? ImpedeQuemAvaliouDeJulgarORecurso, bool? PresidenciaPodeRedesignarAnalise,
    bool? PresidenciaPodeRedesignarRecurso, BancaQueJulgaORecurso? BancaQueJulgaORecurso)
{
    internal static DeclaracoesDaBancaLidas Ler(BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string lista, string citacao)
    {
        string campo = $"{lista}[{banca.PosicaoNoDocumento}]";
        (RegraDeDeliberacao? regra, RecusaDaParte[] recusasDaRegra) = LerRegra(banca, lista);
        Result<ConsequenciaDoDescumprimento?> consequencia = ConsequenciaDaAusenciaNaBanca.Ler(banca.ConsequenciaDaAusencia, $"{campo}.consequenciaDaAusencia");
        Result<DistribuicaoDosCadastrosDaBanca> distribuicao = DistribuicaoDosCadastrosDaBanca.Criar(banca.LimiteDeCadastrosPorAvaliador, banca.FormaDeAtribuicaoAosAvaliadores, citacao, banca.CriterioDeAtribuicaoDoRecurso);
        Result<BancaQueJulgaORecurso?> julgamento = DeclaracaoDaBancaQueJulgaORecurso.Ler(banca.BancaQueJulgaORecurso);
        Result<SessaoELiberacaoDaBanca> sessao = SessaoELiberacaoDaBanca.Criar(banca.FormaDaSessao, banca.LiberacaoDaDeclaracao, citacao);
        ValorLido<ConferenciaDaBancaDeclarada> competencia = LerCompetencia(banca, cadastros, lista, citacao);
        RecusaDaParte Recusa(string caminho, DomainError erro) => new(lista, caminho, banca.PosicaoNoDocumento, banca.Chave, erro);
        RecusaDaParte[] recusas = [.. recusasDaRegra,
            .. consequencia.Errors.Select(e => Recusa(e.Field!, e.Error)),
            .. distribuicao.Errors.Concat(julgamento.Errors).Concat(sessao.Errors).Select(e => Recusa($"{campo}.{e.Field}", e.Error)),
            .. competencia.Recusas];
        return new(regra, consequencia.Value, distribuicao.Value, sessao.Value, competencia.Valor, recusas, banca.ImpedeQuemAvaliouDeJulgarORecurso, banca.PresidenciaPodeRedesignarAnalise, banca.PresidenciaPodeRedesignarRecurso, julgamento.Value);
    }

    internal static (RegraDeDeliberacao? Regra, RecusaDaParte[] Recusas) LerRegra(BancaNoDocumento banca, string lista)
    {
        (RegraDeDeliberacao? regra, IReadOnlyList<FieldError> violacoes) = Deliberacao(banca.RegraDeDeliberacao);
        string campo = $"{lista}[{banca.PosicaoNoDocumento}].regraDeDeliberacao";
        RecusaDaParte[] recusas = [.. violacoes.Select(v => new RecusaDaParte(
            lista, v.NoCaminhoDoItem(campo).Field!, banca.PosicaoNoDocumento, banca.Chave, v.Error))];
        return (regra, recusas);
    }

    internal static (CriterioDeAtribuicaoDoRecurso? Criterio, BancaQueJulgaORecurso? Julgamento, RecusaDaParte[] Recusas) LerDeclaracoesDoRecurso(BancaNoDocumento banca, string lista)
    {
        Result<DistribuicaoDosCadastrosDaBanca> distribuicao = DistribuicaoDosCadastrosDaBanca.Criar(null, null, banca.Chave, banca.CriterioDeAtribuicaoDoRecurso);
        Result<BancaQueJulgaORecurso?> julgamento = DeclaracaoDaBancaQueJulgaORecurso.Ler(banca.BancaQueJulgaORecurso);
        RecusaDaParte[] recusas = [.. distribuicao.Errors.Concat(julgamento.Errors).Select(e => new RecusaDaParte(lista,
            $"{lista}[{banca.PosicaoNoDocumento}].{e.Field}", banca.PosicaoNoDocumento, banca.Chave, e.Error))];
        return (distribuicao.Value?.CriterioDeAtribuicaoDoRecurso, julgamento.Value, recusas);
    }

    private static ValorLido<ConferenciaDaBancaDeclarada> LerCompetencia(BancaNoDocumento banca, CadastrosCitadosNoDocumento cadastros, string lista, string citacao)
    {
        ValorLido<IReadOnlyList<ModalidadeDaConvocacaoCopiada>?> modalidades = LeituraDasModalidadesDaBanca.Ler(banca, cadastros, lista, citacao);
        ValorLido<IReadOnlyList<ItemDeConferencia>?> itens = LeituraDosItensDeConferencia.Ler(banca, cadastros, lista);
        return new(new(ChaveLocal.Criar(banca.Chave).Value, modalidades.Valor, itens.Valor ?? []), [.. modalidades.Recusas, .. itens.Recusas]);
    }

    private static (RegraDeDeliberacao? Regra, IReadOnlyList<FieldError> Violacoes) Deliberacao(DeclaracaoDaDeliberacao? declarada)
    {
        if (declarada is null) return (null, []);
        Result<RegraDeDeliberacao> regra = RegraDeDeliberacao.Criar(declarada);
        return (regra.Value, regra.IsFailure ? regra.Errors : []);
    }

    internal void AplicarEm(BancaRequerida banca)
    {
        banca.DeclararDistribuicaoDosCadastros(Distribuicao!);
        banca.DeclararSessaoELiberacao(SessaoELiberacao!.Sessao, SessaoELiberacao.Liberacao);
        banca.DeclararImpedimentoDeQuemAvaliou(ImpedeQuemAvaliouDeJulgarORecurso);
        banca.DeclararRedesignacao(PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso);
    }

    internal void AplicarEm(BancaDaEtapa banca)
    {
        banca.DeclararDistribuicaoDosCadastros(Distribuicao!);
        banca.DeclararSessaoELiberacao(SessaoELiberacao!.Sessao, SessaoELiberacao.Liberacao);
        banca.DeclararImpedimentoDeQuemAvaliou(ImpedeQuemAvaliouDeJulgarORecurso);
        banca.DeclararRedesignacao(PresidenciaPodeRedesignarAnalise, PresidenciaPodeRedesignarRecurso);
        banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso);
    }
}
