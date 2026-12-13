mkdir -p test-results
export MSBUILDDISABLENODEREUSE=1
echo "== Selecao.IntegrationTests (RetificacaoComInclusao)"; dotnet test tests/Unifesspa.UniPlus.Selecao.IntegrationTests/Unifesspa.UniPlus.Selecao.IntegrationTests.csproj -m:2 --filter "FullyQualifiedName~RetificacaoComInclusao" 2>&1 | tee test-results/selecao-integracao.log | grep -E "Aprovado!|Com falha|Mensagem|Expected|but found" | head -30
echo FIM-DA-PROVA
